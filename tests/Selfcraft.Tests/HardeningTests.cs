using System.Net;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Heißes Metall: ohne Zange verbrennt man sich und lässt es fallen, abkühlen im Wasser, Härten und Anlassen von Eisen und Stahl.</summary>
public static class HardeningTests
{
    private static readonly ushort Iron = Metals.Ingot(Metal.Iron), Steel = Metals.Ingot(Metal.Steel);
    private static readonly ushort IronSword = Metals.Tool(Metal.Iron, MetalTool.Sword), SteelSword = Metals.Tool(Metal.Steel, MetalTool.Sword);
    private static readonly ushort SteelPick = Metals.Tool(Metal.Steel, MetalTool.Pickaxe), IronHammer = Metals.Tool(Metal.Iron, MetalTool.Hammer);
    private const string TooHot = "Heiß! Du brauchst eine Zange.";

    private static ItemStack Hot(ushort id, double t, int count = 1) => Heat.With(new ItemStack(id, count), t);
    private static ItemStack Hard(ushort id, bool cracked = false) => Hardening.With(new ItemStack(id, 1), HardState.Brittle, cracked);
    private static ItemStack Done(ushort id, bool cracked = false) => Hardening.With(new ItemStack(id, 1), HardState.Hardened, cracked);

    // ---------------- Regeln ----------------

    [Test]
    public static void OnlyIronAndSteelHardenAndOnlyTools()
    {
        foreach (var part in ToolMaterials.Shapes.Keys)
        {
            bool tongs = part is MaterialPart.Tongs or MaterialPart.HeavyTongs;
            foreach (var m in new[] { Metal.Iron, Metal.Steel })
                Assert.True(ToolMaterials.Id(m, part) is var id && (id == 0 || Hardening.Hardenable(id) == !tongs && Hardening.HoldsHeat(id)), $"{m} {part}");
            if (ToolMaterials.Id(Metal.Bronze, part) is not 0 and var bronze) Assert.True(!Hardening.Hardenable(bronze) && Hardening.HoldsHeat(bronze), $"Bronze {part}: wird heiß, aber nicht hart");
        }
        Assert.True(Hardening.Hardenable(ProspectItems.HammerOf(Metal.Steel)) && !Hardening.Hardenable(ProspectItems.HammerOf(Metal.Copper)), "Geologenhammer");
        foreach (ushort id in new[] { Iron, Steel, ItemIds.IronPlate, ItemIds.SteelPlate, ItemIds.Bloom, ItemIds.WoodTongs, ItemIds.Crossbow, ItemIds.CrankSaw, ItemIds.Stick })
            Assert.True(!Hardening.Hardenable(id) && !Hardening.HoldsHeat(id), ItemRegistry.Get(id).Name);
        // Wer Hitze in Extra trägt, darf es für nichts anderes brauchen, und liegt einzeln im Feld; Köpfe zu viert, sie stapeln nur bei gleichem Zustand
        foreach (var d in ItemRegistry.All.Where(d => Hardening.HoldsHeat(d.Id)))
            Assert.True((d.Tool is not null || Selfcraft.Core.Content.ToolHeads.ToolOf(d.Id) != 0) && ItemRegistry.MaxStack(d.Id) == (Selfcraft.Core.Content.ToolHeads.ToolOf(d.Id) != 0 ? 4 : 1) && !ElectricItems.IsPowered(d.Id) && Heat.CarriesHeat(d.Id), d.Name);
    }

    [Test]
    public static void QuenchingDependsOnlyOnTheGlow()
    {
        foreach (var (t, want) in new[] { (20.0, QuenchResult.Cooled), (650, QuenchResult.Cooled), (799, QuenchResult.Cooled), (800, QuenchResult.Hard), (875, QuenchResult.Hard),
                     (949, QuenchResult.Hard), (950, QuenchResult.Cracked), (1250, QuenchResult.Cracked) })
        {
            var s = Hot(SteelSword, t);
            Assert.Equal(want, Hardening.Quench(ref s), $"abgeschreckt bei {t} °C");
            Assert.Equal(want == QuenchResult.Cooled ? HardState.Plain : HardState.Brittle, Hardening.StateOf(s), $"{t} °C: Zustand");
            Assert.Equal(want == QuenchResult.Cracked, Hardening.IsCracked(s), $"{t} °C: Risse");
            Assert.True(s.Count == 1 && Heat.Of(s) == System.Math.Max(t, Heat.Ambient), "das Stück ist noch da, so heiß wie zuvor");
        }
        // Man erkennt den Bereich an der Farbe: genau „glüht orange“
        for (int t = 100; t < 1400; t += 10)
            Assert.Equal(Heat.GlowText(t).Contains("orange"), t >= Hardening.QuenchFrom && t < Hardening.QuenchTo, $"{t} °C: {Heat.GlowText(t)}");
        for (int t = 100; t < 1400; t += 10) Assert.Equal(Heat.GlowStep(t) > 0, Heat.GlowText(t).Length > 0, $"{t} °C: Stufe {Heat.GlowStep(t)}");
        var bar = Hot(Steel, 900);
        Assert.True(Hardening.Quench(ref bar) == QuenchResult.Cooled && bar.Extra == 0, "ein Barren wird nur kalt");
        var bronze = Hot(Metals.Tool(Metal.Bronze, MetalTool.Sword), 900);
        Assert.True(Hardening.Quench(ref bronze) == QuenchResult.Cooled && Hardening.StateOf(bronze) == HardState.Plain, "Bronze auch");
    }

    [Test]
    public static void HardIsSharpButBrittleAndTemperedIsBoth()
    {
        foreach (var (id, gain) in new[] { (IronSword, 0.1f), (SteelSword, 0.25f), (SteelPick, 0.25f), (Metals.Tool(Metal.Iron, MetalTool.Axe), 0.1f) })
        {
            var plain = ItemRegistry.Tool(id)!;
            Assert.True(ReferenceEquals(plain, ItemRegistry.Tool(new ItemStack(id, 1))) && ItemRegistry.Durability(new ItemStack(id, 1)) == plain.Durability, "ungehärtet genau wie bisher");
            var hard = ItemRegistry.Tool(Hard(id))!;
            var done = ItemRegistry.Tool(Done(id))!;
            Near(plain.Damage * (1 + gain), hard.Damage, "hart: Schaden");
            Near(plain.Speed > 1 ? plain.Speed * (1 + gain) : 1, hard.Speed, "hart: Tempo");
            Near(plain.Durability * 0.6f, hard.Durability, "hart: hält kürzer", 1);
            Near(hard.Damage, done.Damage, "gehärtet: so scharf wie hart");
            Near(plain.Durability * (1 + gain), done.Durability, "gehärtet: hält länger", 1);
            Near(plain.Durability * (1 + gain) * 0.7f, ItemRegistry.Durability(Done(id, cracked: true)), "gehärtet mit Rissen", 1);
            Assert.True(hard.Tier == plain.Tier && hard.Blow == plain.Blow && hard.ExtraReach == plain.ExtraReach, "sonst dasselbe Werkzeug");
        }
        Assert.True(Hardening.Sharpness(Done(ToolMaterials.Id(Metal.Steel, MaterialPart.Spear))) == 1.25f, "auch geworfen");

        // Abnutzung: verhältnismäßig, nie zerbrochen, nie neu; die Abnutzung ändert am Zustand nichts
        int full = ItemRegistry.Tool(SteelPick)!.Durability;
        var worn = Hot(SteelPick, 850) with { Data = full - 1 };
        Hardening.Quench(ref worn);
        Assert.True(worn.Data < ItemRegistry.Durability(worn) && worn.Data > 0, $"fast zerbrochen bleibt fast zerbrochen ({worn.Data} von {ItemRegistry.Durability(worn)})");
        var half = Hardening.With(new ItemStack(SteelPick, 1, full / 2), HardState.Hardened, false);
        Near(0.5f, half.Data / (float)ItemRegistry.Durability(half), "halb abgenutzt bleibt halb", 0.01f);
        var used = Inventory.Worn(half);
        Assert.True(used.Extra == half.Extra && used.Data == half.Data + 1, "Abnutzen lässt den Zustand stehen");
        var last = Done(SteelPick) with { Data = full }; // ungehärtet wäre es jetzt zerbrochen
        Assert.True(!Inventory.Worn(last).IsEmpty && Inventory.Worn(last, full).IsEmpty, "das gehärtete hält weiter, aber nicht ewig");
        Assert.True((used with { Data = 0 }) is var mended && Hardening.StateOf(mended) == HardState.Hardened, "wer nur die Abnutzung zurücksetzt, lässt es gehärtet");
        Assert.True(!Done(SteelPick).SameKind(new ItemStack(SteelPick, 1)), "gehärtet und ungehärtet sind im Stapel verschieden");
    }

    [Test]
    public static void TemperingNeedsAGentleFireAndTime()
    {
        // Langsam: 260 °C, nach 15 Sekunden gehärtet; vorher läuft es strohgelb, purpurn, blau an
        var s = Hard(SteelSword);
        var words = new List<string>();
        double seconds = 0;
        for (; seconds < 200 && Hardening.StateOf(s) == HardState.Brittle; seconds++)
        {
            Heat.Toward(ref s, 260, 1, Heat.ChargeTau);
            string w = Hardening.TemperText(s);
            if (w.Length > 0 && (words.Count == 0 || words[^1] != w)) words.Add(w);
        }
        Assert.True(Hardening.StateOf(s) == HardState.Hardened && seconds is > 25 and < 80, $"gehärtet nach {seconds} s");
        Assert.True(words.SequenceEqual(["läuft strohgelb an", "läuft purpurn an", "läuft blau an"]), string.Join(", ", words));
        for (int i = 0; i < 300; i++) Heat.Toward(ref s, 260, 1, Heat.ChargeTau);
        Assert.True(Hardening.StateOf(s) == HardState.Hardened, "länger liegen schadet nicht");
        for (int i = 0; i < 900; i++) Heat.Cool(ref s, 1);
        Assert.True(Hardening.StateOf(s) == HardState.Hardened && Heat.Of(s) == Heat.Ambient && ItemRegistry.Describe(s).Contains("gehärtet"), "kalt und gehärtet");

        // Fehlwege: zu heiß nimmt die Härte (auch dem fertigen), zu kühl geschieht nichts, Risse bleiben
        foreach (var start in new[] { Hard(SteelSword), Done(SteelSword), Done(SteelSword, cracked: true) })
        {
            var x = start;
            for (int i = 0; i < 60; i++) Heat.Toward(ref x, 1300, 1, Heat.ChargeTau);
            Assert.True(Hardening.StateOf(x) == HardState.Plain && Hardening.IsCracked(x) == Hardening.IsCracked(start), "in der Glut verliert es die Härte, Risse bleiben");
        }
        var cool = Hard(SteelSword);
        for (int i = 0; i < 600; i++) Heat.Toward(ref cool, 150, 1, Heat.ChargeTau);
        Assert.True(Hardening.StateOf(cool) == HardState.Brittle && Hardening.TemperOf(cool) == 0, "150 °C sind zu wenig");
        var dropped = Hot(SteelSword, 1000);
        while (Heat.Of(dropped) > Heat.Ambient) Heat.Cool(ref dropped, 1);
        Assert.Equal(HardState.Plain, Hardening.StateOf(dropped), "an der Luft ausgekühlt: ungehärtet");
        // Frisch abgeschreckt in 1 bis 2 Sekunden kalt, dabei lässt nichts an
        var wet = Hot(SteelSword, 900);
        Hardening.Quench(ref wet);
        double t = 0;
        for (; Heat.Of(wet) > Heat.Ambient; t += 0.1) Heat.CoolInWater(ref wet, 0.1);
        Assert.True(t is > 0.8 and < 2 && Hardening.StateOf(wet) == HardState.Brittle && Hardening.TemperOf(wet) == 0, $"kalt nach {t:0.0} s");

        // Holz auf der Kochstelle passt, Holzkohle nicht
        Assert.True(Hardening.OnFire(800) is > Hardening.TemperFrom and < Tongs.HotFrom && Hardening.OnFire(700) > Hardening.TemperFrom, "über Holz");
        Assert.True(Hardening.OnFire(Heat.FuelTemperature(ItemIds.Charcoal)) > Hardening.SoftenFrom, "über Holzkohle glüht es wieder");
    }

    [Test]
    public static void NamesSayGlowAndState()
    {
        string Text(ItemStack s) => ItemRegistry.Describe(s);
        Assert.True(!Text(new ItemStack(SteelSword, 1)).Contains("härt") && !Text(new ItemStack(SteelSword, 1)).Contains("°C"), Text(new ItemStack(SteelSword, 1)));
        Assert.True(Text(Hot(SteelSword, 870)) is var hot && hot.Contains("870 °C") && hot.Contains("orange"), Text(Hot(SteelSword, 870)));
        Assert.True(Text(Hard(IronHammer)).Contains(", spröde") && Text(Done(IronHammer)).Contains(", gehärtet") && Text(Done(IronHammer, true)).Contains("gehärtet, rissig"), Text(Done(IronHammer, true)));
        Assert.True(Text(Done(SteelPick)).Contains($"{ItemRegistry.Durability(Done(SteelPick))}") && Text(Done(SteelPick)).Contains("Stufe"), Text(Done(SteelPick)));
        // Aussehen in einem Byte
        Assert.Equal((byte)0, Hardening.Look(new ItemStack(SteelSword, 1)), "gewöhnlich");
        Assert.Equal((HardState.Hardened, 0), Hardening.SplitLook(Hardening.Look(Done(SteelSword))), "gehärtet");
        Assert.Equal((HardState.Plain, 3), Hardening.SplitLook(Hardening.Look(Hot(SteelSword, 870))), "orange");
        Assert.Equal((HardState.Plain, 4), Hardening.SplitLook(Hardening.Look(Hot(Iron, 1000))), "auch ein Barren glüht");
        // Der Tiegel behält sein Metall
        var pot = Casting.Molten(Metal.Copper, 80, 1200);
        var solid = Heat.Doused(pot);
        Assert.True(solid.Id == ItemIds.CrucibleMolten && Casting.Unpack(solid.Data) is { Metal: Metal.Copper, Units: 80, Temperature: < 30 }, "erstarrt, nichts verloren");
    }

    // ---------------- Aussehen ----------------

    private static HashSet<int> Tiles(MeshData m) => [.. m.Layers.Select(l => (int)l)];

    /// <summary>Jedes härtbare Stück sieht hart, gehärtet und glühend verschieden aus; der Stiel und die Form bleiben, wie sie sind.</summary>
    [Test]
    public static void EveryStateLooksDifferent()
    {
        byte brittle = Hardening.LookOf(HardState.Brittle, 0), done = Hardening.LookOf(HardState.Hardened, 0), glow = Hardening.LookOf(HardState.Plain, 3);
        int checkedTools = 0;
        foreach (var d in ItemRegistry.All.Where(d => Hardening.HoldsHeat(d.Id)))
        {
            var plain = Models.Item(d.Id);
            var hot = Models.Item(d.Id, glow);
            Assert.True(Tiles(hot).Contains(Models.GlowTile(3)) && hot.Layers.Count(l => Models.QuenchGlows((int)l)) >= hot.VertexCount / 12, d.Name + ": glüht");
            if (!Hardening.Hardenable(d.Id)) continue;
            checkedTools++;
            MeshData hard = Models.Item(d.Id, brittle), tempered = Models.Item(d.Id, done);
            Assert.Equal(plain.VertexCount, hard.VertexCount, d.Name + ": dieselbe Form");
            var (a, b, c) = (Tiles(plain), Tiles(hard), Tiles(tempered));
            Assert.True(!b.SetEquals(a) && !c.SetEquals(a) && !c.SetEquals(b), d.Name + ": hart, gehärtet und gewöhnlich lassen sich unterscheiden");
            Assert.True(!a.Any(IsNew) && b.Any(IsNew) && c.Count(IsNew) >= 1, d.Name + ": eigene Flächen");
            Assert.True(a.Where(t => t is var x && (x == BlockRegistry.TileToolWood || x == BlockRegistry.TileToolBone)).All(t => b.Contains(t) && c.Contains(t) && Tiles(hot).Contains(t)), d.Name + ": der Stiel bleibt");
            // Gehärtet bleibt es Stahl: Nur Schneide, Spitze oder Bahn sind angelaufen, Parierstange, Knauf und Griff nicht
            var boxes = Models.Tool(d.Id, done)!;
            var tinted = boxes.Where(b => IsNew(b.Tile)).ToList();
            var metal = Hardening.MetalOf(d.Id)!.Value;
            float Front(IEnumerable<ModelBox> of) => of.Sum(b => (b.X1 - b.X0) * (b.Y1 - b.Y0));
            float share = Front(tinted) / Front(boxes.Where(b => IsNew(b.Tile) || b.Tile == ToolMaterials.SurfaceTile(metal) || b.Tile == ToolMaterials.EdgeTile(metal)));
            Assert.True(share < 0.45f, $"{d.Name}: {share:P0} des Metalls sind angelaufen, das ist kein Saum mehr");
            Assert.True(Selfcraft.Core.Content.ToolHeads.ToolOf(d.Id) != 0 || tinted.All(b => b.Y0 > -3.6f), d.Name + ": Griff, Knauf und Parierstange bleiben blank");
            // Das Bild im Fach: derselbe Umriss, andere Farben
            byte[] normal = TextureAtlas.ToolIconRgba(d.Id, 0), other = TextureAtlas.ToolIconRgba(d.Id, brittle), third = TextureAtlas.ToolIconRgba(d.Id, done);
            Assert.True(!normal.SequenceEqual(other) && !normal.SequenceEqual(third) && !other.SequenceEqual(third), d.Name + ": das Bild zeigt es");
            for (int i = 3; i < normal.Length; i += 4) Assert.True(normal[i] == other[i], d.Name + ": derselbe Umriss");
        }
        Assert.True(checkedTools >= 20, $"{checkedTools} härtbare Stücke");
        // Barren und Walzgut sind ganz aus Metall
        foreach (ushort id in new[] { Iron, Steel, ItemIds.Bloom })
            Assert.True(Models.Item(id, glow) is var m && m.VertexCount == Models.Item(id).VertexCount && m.Layers.All(l => (int)l == Models.GlowTile(3)), ItemRegistry.Get(id).Name + " glüht ganz");
        static bool IsNew(int tile) => tile >= BlockRegistry.TileQuench0 && tile < BlockRegistry.TileQuench0 + BlockRegistry.QuenchTiles;
    }

    /// <summary>Hart ist blauer als das blanke Metall, angelassen gelblich mit blassblauem Saum, alles matt; die Glut wird von Stufe zu Stufe heller.</summary>
    [Test]
    public static void ColorsTellTheState()
    {
        (double R, double G, double B) Mean(int tile)
        {
            byte[] t = TextureAtlas.BuildTileRgba(tile);
            double r = 0, g = 0, b = 0;
            for (int i = 0; i < t.Length; i += 4) (r, g, b) = (r + t[i], g + t[i + 1], b + t[i + 2]);
            double n = t.Length / 4.0;
            return (r / n, g / n, b / n);
        }
        double before = 0;
        for (int step = 1; step <= 5; step++)
        {
            var (r, g, b) = Mean(Models.GlowTile(step));
            Assert.True(r > g && g >= b && r + g + b > before + 40, $"Glut {step}: {r:0} {g:0} {b:0}");
            before = r + g + b;
        }
        foreach (int steel in new[] { 0, 1 })
        {
            var face = Mean(ToolMaterials.SurfaceTile(steel == 1 ? Metal.Steel : Metal.Iron));
            var hard = Mean(BlockRegistry.TileQuench0 + steel);
            var straw = Mean(BlockRegistry.TileQuench0 + 4 + steel);
            var seam = Mean(BlockRegistry.TileQuench0 + 6 + steel);
            Assert.True(hard.B - hard.R > face.B - face.R + 12 && hard.B - hard.R < 30, $"hart ist blauer als blank, aber matt: {hard} gegen {face}");
            Assert.True(straw.R > straw.B + 20 && straw.G > straw.B + 12 && straw.R < straw.B + 42, $"matt strohgelb, kein Gold: {straw}");
            Assert.True(seam.B > seam.R + 12 && seam.B < seam.R + 34, $"blassblau, kein Edelstein: {seam}");
        }
    }

    /// <summary>Mitspieler, Boden, Esse und Amboss zeigen, ob ein Stück glüht, spröde oder gehärtet ist.</summary>
    [Test]
    public static void OthersSeeTheState()
    {
        using var g = new Game();
        BlockPos forge = g.Feet.Offset(-2, 0, 0), anvil = g.Feet.Offset(2, 0, 0);
        g.Set((forge, BlockIds.Forge), (anvil, BlockIds.Anvil));
        using var bernd = GameClient.Connect("127.0.0.1", g.Server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void Both(Func<bool> condition, string what) => g.Wait(() => { bernd.Poll(_ => { }); return condition(); }, what);
        byte Seen() => bernd.OthersHeld.ContainsKey(g.Anna.PlayerId) ? Hardening.Look(bernd.HeldOf(g.Anna.PlayerId)) : (byte)255;

        g.Tongs(true);
        g.Hold(Done(SteelSword));
        Both(() => Seen() == Hardening.LookOf(HardState.Hardened, 0), "Bernd sieht die gehärtete Klinge");
        g.Hold(Hard(SteelSword));
        Both(() => Seen() == Hardening.LookOf(HardState.Brittle, 0), "die spröde");
        g.Hold(Hot(SteelSword, 840));
        Both(() => Seen() == Hardening.LookOf(HardState.Plain, 3), "die orange glühende");
        Both(() => Seen() == Hardening.LookOf(HardState.Plain, 2), "und dass sie abkühlt");
        g.Hold(ItemStack.Empty);

        g.Server.DropItemForTest(g.Feet.Offset(0, 0, 4).Center, Hot(Iron, 960));
        byte Lying() => bernd.Entities.Values.FirstOrDefault(e => e.ItemId == Iron) is { } e ? e.Look : (byte)255;
        Both(() => Lying() == Hardening.LookOf(HardState.Plain, 4), "am Boden glüht der Barren gelb");
        Both(() => Lying() == Hardening.LookOf(HardState.Plain, 3), "dann orange");

        g.Server.SetFireTemperatureForTest(forge, 900);
        g.Server.PutInContainerForTest(forge, ContainerRules.ForgeHeatSlot, Hot(SteelSword, 700));
        Both(() => bernd.Displays.TryGetValue(forge, out var on) && on.Length == HearthView.ForgeState + 1 && on[HearthView.ForgePiece].Id == SteelSword && Hardening.Look(on[0]) != 0, "das Schwert liegt sichtbar in der Esse");

        g.Server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Hot(SteelSword, 900));
        Both(() => bernd.Anvils.TryGetValue(anvil, out var v) && v.Item.Id == SteelSword && Hardening.SplitLook(Hardening.Look(v.Item)).Glow == 3, "und heiß auf dem Amboss");
        Assert.True(bernd.Anvils[anvil].Voxels.All(x => x == AnvilWork.Empty), "als fertiges Stück, nicht als Rohling aus Würfeln");
        Both(() => Hardening.SplitLook(Hardening.Look(bernd.Anvils[anvil].Item)).Glow == 2, "auch dort kühlt es sichtbar ab");
    }

    /// <summary>Eine Zahl je Hand trägt Glut und Härte oder Holzart und Bauart: Kein Gegenstand hat beides, und keins verdrängt das andere.</summary>
    [Test]
    public static void WoodBuildAndGlowTravelSideBySide()
    {
        foreach (var d in ItemRegistry.All)
        {
            Assert.True(!Heat.CarriesHeat(d.Id) || !GunState.Has(d.Id) && !GunWood.Carries(d.Id), d.Name + " hätte Glut und Holzart oder Bauart zugleich, dann reicht eine Zahl nicht");
            Assert.True(!Hardening.Hardenable(d.Id) || WeaponBench.Repair(d.Id) is null, d.Name + " ließe sich härten und an der Waffenbank ausbessern: Dann muss das Ausbessern den Zustand behalten");
            // Bögen, Armbrüste, Stäbe und Schäfte tragen ihr Holz, geladen oder nicht
            if (GunWood.Carries(d.Id))
            {
                var wood = GunWood.With(new ItemStack(d.Id, 1), 3);
                Assert.True(HeldLook.Extra(wood) == 3 << GunWood.Shift && HeldLook.Of(wood) == wood && Hardening.Look(wood) == 0, d.Name + ": die Holzart kommt an, sonst nichts");
                if (Hunting.IsCrossbow(d.Id)) Assert.Equal(wood, HeldLook.Of(Hunting.WithLoad(wood, ItemIds.IronBolt, 1)), d.Name + ": die Ladung sieht man nicht");
            }
            if (!Heat.CarriesHeat(d.Id)) continue;
            foreach (var state in Hardening.Hardenable(d.Id) ? new[] { HardState.Plain, HardState.Brittle, HardState.Hardened } : [HardState.Plain])
            for (int glow = 0; glow <= (d.Id == ItemIds.CrucibleMolten ? 0 : 5); glow++)
            {
                byte look = Hardening.LookOf(state, glow);
                var seen = HeldLook.Stack(d.Id, look);
                Assert.True(seen.Id == d.Id && HeldLook.Extra(seen) == look && HeldLook.Of(seen) == seen, $"{d.Name}: {state}, Glut {glow} kommt als {HeldLook.Extra(seen)} an");
            }
        }

        using var g = new Game();
        using var bernd = GameClient.Connect("127.0.0.1", g.Server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void Both(Func<bool> condition, string what) => g.Wait(() => { bernd.Poll(_ => { }); return condition(); }, what);
        ItemStack Main() => bernd.HeldOf(g.Anna.PlayerId);
        ItemStack Off() => bernd.HeldOf(g.Anna.PlayerId, off: true);
        ushort crossbow = ItemRegistry.All.First(d => GunWood.Carries(d.Id) && Hunting.IsCrossbow(d.Id)).Id;
        ushort wooden = ItemRegistry.All.First(d => GunWood.Carries(d.Id) && Hunting.LauncherOf(d.Id) is not null && !Hunting.IsCrossbow(d.Id)).Id; // ein Bogen
        ushort shaft = ItemRegistry.All.First(d => GunWood.Carries(d.Id) && Hunting.LauncherOf(d.Id) is null).Id; // ein Schaft oder Stab
        var stock = GunWood.With(new ItemStack(wooden, 1), 3);

        // Holzart rechts, Härte links; dann ändert sich jede Hand für sich
        g.Server.SetOffHandForTest("Anna", Done(SteelSword));
        foreach (ushort id in new[] { shaft, crossbow, wooden })
        {
            g.Hold(GunWood.With(new ItemStack(id, 1), 3));
            Both(() => Main().Id == id && GunWood.Of(Main()) == 3 && Off().Id == SteelSword && Hardening.StateOf(Off()) == HardState.Hardened,
                ItemRegistry.Get(id).Name + ": Holzart und gehärtete Klinge zugleich");
        }
        g.Server.SetOffHandForTest("Anna", Hard(SteelSword));
        Both(() => Hardening.StateOf(Off()) == HardState.Brittle && GunWood.Of(Main()) == 3, "nur die Klinge ist jetzt spröde");
        g.Server.SetSlotForTest("Anna", 0, GunWood.With(stock, 1));
        Both(() => GunWood.Of(Main()) == 1 && Hardening.StateOf(Off()) == HardState.Brittle, "nur das Holz ist ein anderes");

        // Umbau rechts
        g.Hold(new ItemStack(ItemIds.Musket, 1), 1);
        g.Server.SetSlotForTest("Anna", 2, new ItemStack(ItemIds.Bayonet, 1));
        g.Wait(() => g.Have(ItemIds.Bayonet) == 1, "Bajonett");
        g.Anna.FitGunPart(1, PartSlot.Muzzle, 2);
        Both(() => Main().Id == ItemIds.Musket && bernd.Guns.Of(Main())?[PartSlot.Muzzle].Item == ItemIds.Bayonet && Hardening.StateOf(Off()) == HardState.Brittle, "Bajonett und spröde Klinge zugleich");

        // Glühendes geht nur mit der Zange in der anderen Hand
        g.Hold(new ItemStack(ItemIds.SteelTongs, 1), 3);
        g.Server.SetOffHandForTest("Anna", Hot(SteelSword, 1050));
        Both(() => Main().Id == ItemIds.SteelTongs && HeldLook.Extra(Main()) == 0 && Hardening.SplitLook(Hardening.Look(Off())) == (HardState.Plain, 4), "Zange rechts, glühende Klinge links");

        // Am Boden dasselbe nebeneinander
        var musket = g.Anna.Inventory[1];
        g.Server.DropItemForTest(g.Feet.Offset(0, 0, 4).Center, Hot(Iron, 975)); // Barren kühlen langsam: knapp über der nächsten Glutstufe
        g.Server.DropItemForTest(g.Feet.Offset(3, 0, 4).Center, stock);
        g.Server.DropItemForTest(g.Feet.Offset(-3, 0, 4).Center, musket);
        ItemStack Lies(ushort id) => bernd.Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Item && e.ItemId == id)?.Item ?? ItemStack.Empty;
        Both(() => Hardening.SplitLook(Hardening.Look(Lies(Iron))).Glow == 4 && GunWood.Of(Lies(wooden)) == 3 && bernd.Guns.Of(Lies(ItemIds.Musket))?[PartSlot.Muzzle].Item == ItemIds.Bayonet, "glühender Barren, Holzart und Umbau am Boden");
        Both(() => Hardening.SplitLook(Hardening.Look(Lies(Iron))).Glow == 3 && GunWood.Of(Lies(wooden)) == 3, "der Barren wird dunkler, das Holz bleibt");
    }

    private static void Near(float want, float have, string what, float within = 0.01f) =>
        Assert.True(System.Math.Abs(want - have) <= within, $"{what}: {have} statt {want}");

    // ---------------- Auf dem Server ----------------

    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos Feet;
        public readonly List<string> Chats = [];
        public readonly List<Sound> Heard = [];
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null, double fireSpeed = 1)
        {
            (_dir, _keep) = (dir ?? MechanicsTests.TempDir(), dir is not null);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
                FireSpeed = fireSpeed,
            });
            Server.Start();
            Server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Wait(() => Anna.World.HasChunk(Feet.Chunk) && Anna.Stats is not null && Server.PositionForTest("Anna") is not null, "Chunk");
            Server.WeatherForce = WeatherForce.Clear;
            Server.KeepBagsForTest = true;
            if (dir is not null && Anna.World.GetBlock(Feet.Offset(0, -1, 0)) == BlockIds.Planks) return; // eine geladene Welt steht schon
            Luggage.Wear(Server, Anna, Pump);
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -5; dz <= 5; dz++)
            for (int dx = -5; dx <= 5; dx++)
            {
                blocks.Add((Feet.Offset(dx, -2, dz), BlockIds.Granite));
                blocks.Add((Feet.Offset(dx, -1, dz), BlockIds.Planks));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((Feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            Server.SetBlocks([.. blocks]);
            Wait(() => Block(Feet.Offset(5, -1, 5)) == BlockIds.Planks && Block(Feet.Offset(0, 1, 0)) == BlockIds.Air, "Boden steht");
        }

        public void Pump() => Anna.Poll(e =>
        {
            if (e is ClientEvent.Chat c) Chats.Add(c.Text);
            if (e is ClientEvent.SoundPlayed p) Heard.Add(p.Sound);
        });
        public void Wait(Func<bool> condition, string what, int ms = 20000) => Assert.Eventually(condition, Pump, what, ms);

        public void Idle(int ms)
        {
            long end = Environment.TickCount64 + ms;
            while (Environment.TickCount64 < end) { Pump(); Thread.Sleep(20); }
        }

        public ushort Block(BlockPos pos) => Anna.World.GetBlock(pos);
        /// <summary>Was in diesem Feld liegt; ein leerer Behälter wird aufgeräumt, dann ist das Feld leer.</summary>
        public ItemStack Slot(BlockPos pos, int slot) => Server.ContainerSlotsForTest(pos) is { Length: > 0 } slots ? slots[slot] : ItemStack.Empty;
        public int Have(ushort id) => Anna.Inventory.CountOf(id);

        public void Set(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            Wait(() => blocks.All(b => Block(b.Pos) == b.Id), "Blöcke stehen");
        }

        /// <summary>Ein Stück in die Hand; Heißes kühlt auf dem Weg schon ein wenig ab.</summary>
        public void Hold(ItemStack stack, int slot = 0)
        {
            Server.SetSlotForTest("Anna", slot, ItemStack.Empty); // sonst sähe man noch das Stück davor
            Wait(() => Anna.Inventory[slot].IsEmpty, "Hand leer");
            Server.SetSlotForTest("Anna", slot, stack);
            Anna.SelectSlot(slot);
            Wait(() => Anna.Inventory[slot].Id == stack.Id && Anna.Inventory[slot].Count == stack.Count && Anna.Inventory.Selected == slot, "in der Hand");
        }

        public void Tongs(bool on)
        {
            Server.SetOffHandForTest("Anna", on ? new ItemStack(ItemIds.SteelTongs, 1) : ItemStack.Empty);
            Wait(() => Anna.OffHand.IsEmpty != on, on ? "Zange in der Nebenhand" : "keine Zange");
        }

        /// <summary>Alles, was Anna bei sich hat: Gepäck, Nebenhand und Mauszeiger.</summary>
        public int Carries(ushort id) => Have(id) + (Anna.OffHand.Id == id ? Anna.OffHand.Count : 0) + (Anna.Cursor.Id == id ? Anna.Cursor.Count : 0);
        public int Lying(ushort id) => Server.LyingForTest().Where(x => x.Item.Id == id).Sum(x => x.Item.Count);

        /// <summary>
        /// Dasselbe Heiße dreimal genommen: mit bloßen Händen verbrennt man sich einmal und lässt alles fallen, mit der Zange in der Neben- oder der Haupthand
        /// behält man es. Die Menge bleibt immer gleich.
        /// </summary>
        public void Grab(string where, Action put, Action take, ushort id, int count, Func<bool> gone, bool mainHand = true)
        {
            foreach (string tongs in mainHand ? new[] { "ohne Zange", "Zange in der Nebenhand", "Zange in der Haupthand" } : ["ohne Zange", "Zange in der Nebenhand"])
            {
                string what = $"{where}, {tongs}";
                Server.ClearInventoryForTest("Anna");
                Server.ClearLyingForTest();
                Tongs(tongs == "Zange in der Nebenhand");
                Hold(tongs == "Zange in der Haupthand" ? new ItemStack(ItemIds.SteelTongs, 1) : ItemStack.Empty);
                Server.SetHealthForTest("Anna", 15);
                Wait(() => Anna.Stats!.Health > 14.9f, what + ": gesund");
                put();
                Heard.Clear();
                take();
                try
                {
                    if (tongs == "ohne Zange")
                    {
                        Wait(() => Lying(id) == count && Carries(id) == 0 && gone(), what + ": genommen und fallen gelassen", 8000);
                        Wait(() => Anna.Stats!.Health < 14 && Heard.Contains(Sound.Scorch) && Heard.Contains(Sound.HissShort), what + ": verbrannt", 4000);
                        Assert.True(Anna.Stats!.Health >= 15 - Selfcraft.Core.Items.Tongs.BurnPerGrip - 0.1f && Heard.Count(h => h == Sound.Scorch) == 1, what + $": ein Griff, Leben {Anna.Stats!.Health:0.0}");
                    }
                    else
                    {
                        Wait(() => Carries(id) == count && gone(), what + ": genommen", 8000);
                        Idle(300);
                        Assert.True(Carries(id) == count && Lying(id) == 0 && Anna.Stats!.Health > 14.9f && !Heard.Contains(Sound.Scorch), what + ": behalten, kein Schaden");
                    }
                }
                catch (Exception e)
                {
                    throw new Exception($"{e.Message}; Gepäck: {string.Join(", ", Anna.Inventory.Snapshot().Where(x => !x.IsEmpty))}; Nebenhand: {Anna.OffHand}; Mauszeiger: {Anna.Cursor}; am Boden: {string.Join(", ", Server.LyingForTest())}; gesagt: {string.Join(" | ", Chats)}", e);
                }
                Anna.CloseInventory();
            }
            Server.ClearInventoryForTest("Anna");
            Server.ClearLyingForTest();
            Wait(() => Carries(id) == 0, where + ": aufgeräumt");
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    [Test]
    public static void WhoGrabsHotThingsNeedsTongs()
    {
        using var g = new Game();
        BlockPos anvil = g.Feet.Offset(2, 0, 0), forge = g.Feet.Offset(-2, 0, 0), chest = g.Feet.Offset(0, 0, 2), fire = g.Feet.Offset(2, 0, 2), wall = g.Feet.Offset(-2, 0, 2), mold = g.Feet.Offset(0, 0, -2);
        g.Set((wall.Offset(-1, 0, 0), BlockIds.Granite), (wall.Offset(1, 0, 0), BlockIds.Granite), (wall.Offset(0, 0, 1), BlockIds.Granite), (wall.Offset(0, 0, -1), BlockIds.Granite)); // das Regal hängt an einer Wand
        g.Set((anvil, BlockIds.Anvil), (forge, BlockIds.Forge), (chest, BlockIds.Chest), (fire, BlockIds.Campfire), (wall, Shelves.Board), (mold, BlockIds.CastingMold));
        void Open(BlockPos pos, ContainerKind kind)
        {
            g.Anna.UseBlock(pos);
            g.Wait(() => g.Anna.Container?.Kind == kind, kind + " offen");
        }

        // Amboss: ein angefangenes Stück und ein fertiges Werkzeug
        var recipe = Forging.For(Iron).First(r => r.Output.Id == IronSword);
        ushort piece = Forging.PieceItem(Metal.Iron);
        g.Tongs(true);
        g.Hold(Hot(Iron, 1200));
        g.Anna.UseBlock(anvil);
        g.Wait(() => g.Anna.Smith is not null, "Vorlagenwahl");
        g.Anna.SmithAction(SmithActionKind.Select, anvil, recipe: recipe.Id);
        g.Wait(() => g.Anna.PieceOn(anvil) is not null, "angefangen");
        var begun = g.Slot(anvil, ContainerRules.AnvilInputSlot);
        g.Grab("Amboss, Stück", () => g.Server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, begun), () => g.Anna.UseBlock(anvil), piece, 1, () => g.Slot(anvil, ContainerRules.AnvilInputSlot).IsEmpty);
        void Handle() => g.Server.SetSlotForTest("Anna", 8, new ItemStack(ItemIds.Stick, 1)); // für den Stiel
        g.Grab("Amboss, Fertiges", () => { Handle(); g.Server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Hot(IronSword, 1000)); }, () => g.Anna.UseBlock(anvil), IronSword, 1, () => g.Slot(anvil, ContainerRules.AnvilInputSlot).IsEmpty);

        // Esse: im Fenster auf den Mauszeiger und mit Umschalt+Klick ins Gepäck, dazu mit der Zange gleich aus der Glut
        g.Server.SetFireTemperatureForTest(forge, 1200);
        foreach (int button in new[] { 0, 2 })
            g.Grab($"Esse, Taste {button}", () => { g.Server.PutInContainerForTest(forge, ContainerRules.ForgeHeatSlot, ItemStack.Empty); Open(forge, ContainerKind.Forge); g.Server.PutInContainerForTest(forge, ContainerRules.ForgeHeatSlot, Hot(Iron, 1100, 2)); },
                () => g.Anna.ClickSlot(SlotArea.Container, ContainerRules.ForgeHeatSlot, button), Iron, 2, () => g.Slot(forge, ContainerRules.ForgeHeatSlot).IsEmpty);
        foreach (bool main in new[] { false, true })
        {
            g.Server.PutInContainerForTest(forge, ContainerRules.ForgeHeatSlot, Hot(Iron, 1100));
            g.Tongs(!main);
            g.Hold(main ? new ItemStack(ItemIds.SteelTongs, 1) : ItemStack.Empty);
            g.Anna.UseBlock(forge);
            g.Wait(() => (main ? g.Anna.OffHand : g.Anna.Inventory[0]).Id == Iron && g.Slot(forge, ContainerRules.ForgeHeatSlot).IsEmpty, "mit der Zange in die andere Hand");
            g.Anna.UseBlock(forge);
            g.Wait(() => g.Slot(forge, ContainerRules.ForgeHeatSlot).Id == Iron && g.Carries(Iron) == 0, "und wieder hinein");
        }

        // Feuerstelle: der volle Tiegel
        int vessel = ContainerRules.VesselSlot(ContainerKind.Campfire);
        g.Grab("Tiegel", () => { g.Server.PutInContainerForTest(fire, vessel, Casting.Molten(Metal.Copper, 60, 1200)); g.Server.SetFireTemperatureForTest(fire, 1200); Open(fire, ContainerKind.Campfire); },
            () => g.Anna.ClickSlot(SlotArea.Container, vessel, 2), ItemIds.CrucibleMolten, 1, () => g.Slot(fire, vessel).IsEmpty);

        // Gussform: der Guss kommt so heiß heraus wie die Form
        ushort cast = Metals.CastResult(MoldShape.Pickaxe, Metal.Copper);
        g.Grab("Gussform", () =>
        {
            Handle();
            g.Server.PutInContainerForTest(mold, 0, new ItemStack(Metals.Mold(MoldShape.Pickaxe), 1));
            var (off, hand) = (g.Anna.OffHand, g.Anna.Inventory[0]);
            g.Tongs(true);
            g.Hold(Casting.Molten(Metal.Copper, 100, 1200));
            g.Anna.UseBlock(mold);
            g.Wait(() => g.Server.MoldAt(mold).Units == 100, "gegossen");
            g.Hold(hand);
            g.Tongs(!off.IsEmpty);
            g.Wait(() => g.Server.MoldAt(mold).Temperature < 1060, "erstarrt");
        }, () => g.Anna.UseBlock(mold), cast, 1, () => g.Server.MoldAt(mold).Units == 0);

        // Truhe: alles, die Hälfte, mit Umschalt; auch im Tausch gegen Kaltes, das dann in der Truhe liegt
        foreach (var (button, count) in new[] { (0, 3), (1, 2), (2, 3) })
            g.Grab($"Truhe, Taste {button}", () => { g.Server.PutInContainerForTest(chest, 0, Hot(Iron, 1100, 3)); Open(chest, ContainerKind.Chest); },
                () => g.Anna.ClickSlot(SlotArea.Container, 0, button), Iron, count, () => g.Slot(chest, 0).Count == 3 - count);
        g.Grab("Truhe, Tausch", () =>
        {
            g.Server.SetSlotForTest("Anna", 9, new ItemStack(ItemIds.Stick, 4));
            g.Server.PutInContainerForTest(chest, 0, Hot(Iron, 1100, 3));
            g.Wait(() => g.Have(ItemIds.Stick) == 4, "Stöcke");
            Open(chest, ContainerKind.Chest);
            g.Anna.ClickSlot(SlotArea.Inventory, 9, 0);
            g.Wait(() => g.Anna.Cursor.Id == ItemIds.Stick, "Stöcke am Mauszeiger");
        }, () => g.Anna.ClickSlot(SlotArea.Container, 0, 0), Iron, 3, () => g.Slot(chest, 0) == new ItemStack(ItemIds.Stick, 4));

        // Regal und Boden
        g.Grab("Regal", () => g.Server.PutInContainerForTest(wall, 0, Hot(IronSword, 1000)), () => g.Anna.UseBlock(wall, spot: Place(0)), IronSword, 1, () => g.Slot(wall, 0).IsEmpty, mainHand: false); // eine Zange stellte man dazu
        g.Grab("Boden", () => { }, () => g.Server.DropItemForTest(g.Anna.StartPosition + new Vec3d(0, 0.3, 0), Hot(Iron, 1200, 5)), Iron, 5, () => true);
    }

    private static PlaceSpot? Place(int place)
    {
        for (byte y = 1; y < 16; y += 3)
        for (byte x = 1; x < 16; x += 3)
        for (byte z = 1; z < 16; z += 3)
            if (Shelves.PlaceAt(Shelves.Board, new PlaceSpot(x, y, z), new ItemStack[Shelves.PlacesOf(ContainerKind.Shelf)], 0) == place) return new PlaceSpot(x, y, z);
        return null;
    }

    [Test]
    public static void EveryPocketLetsGoOfHotThings()
    {
        using var g = new Game();
        g.Tongs(false);
        void Healthy(float health = 15)
        {
            g.Server.SetHealthForTest("Anna", health);
            g.Wait(() => System.Math.Abs(g.Anna.Stats!.Health - health) < 0.05f, "Leben gesetzt");
            g.Heard.Clear();
        }

        // Jeder Platz, und nur das Heiße fällt
        g.Server.SetSlotForTest("Anna", 3, new ItemStack(ItemIds.Stick, 7));
        g.Server.SetSlotForTest("Anna", 26, Hot(Iron, Tongs.HotFrom - 20, 2));
        foreach (var (what, put) in new (string, Action<ItemStack>)[]
                 {
                     ("im Rucksack", x => g.Server.SetSlotForTest("Anna", 25, x)),
                     ("in der Hand", x => g.Server.SetSlotForTest("Anna", 0, x)),
                     ("in der Nebenhand", x => g.Server.SetOffHandForTest("Anna", x)),
                 })
        {
            Healthy();
            put(Hot(IronSword, 600));
            g.Wait(() => g.Lying(IronSword) == 1 && g.Anna.Stats!.Health < 14, what + ": verbrannt und fallen gelassen", 4000);
            Assert.True(g.Carries(IronSword) == 0 && g.Have(ItemIds.Stick) == 7 && g.Have(Iron) == 2, what + ": alles andere bleibt");
            g.Server.ClearLyingForTest();
        }
        g.Idle(1200);
        Assert.True(g.Have(Iron) == 2 && g.Lying(Iron) == 0, "unter 300 °C lässt man nichts fallen");

        // Mehrere heiße Stapel sind ein Griff; der allein tötet nicht
        Healthy();
        g.Server.PlaceForTest("Anna", (20, Hot(Iron, 1100, 16)), (21, Hot(Steel, 1200, 9)), (22, Casting.Molten(Metal.Copper, 100, 1200)));
        g.Wait(() => g.Lying(Iron) == 16 && g.Lying(Steel) == 9 && g.Lying(ItemIds.CrucibleMolten) == 1, "alles liegt da, nichts fehlt");
        g.Wait(() => g.Anna.Stats!.Health < 14, "ein Griff");
        g.Idle(300);
        Assert.True(g.Anna.Stats!.Health >= 15 - Tongs.BurnPerGrip - 0.1f && g.Heard.Count(h => h == Sound.Scorch) == 1, $"Schaden wie von einem Stück: {g.Anna.Stats!.Health}");
        g.Server.ClearLyingForTest();
        Healthy(1);
        g.Server.SetSlotForTest("Anna", 25, Hot(IronSword, 600));
        g.Wait(() => g.Lying(IronSword) == 1, "auch mit wenig Leben");
        g.Idle(300);
        Assert.True(!g.Anna.IsDead && g.Anna.Stats!.Health is > 0 and < 1, $"ein Griff tötet nicht: {g.Anna.Stats!.Health}");
        g.Server.ClearLyingForTest();

        // Keine Schleife: Es bleibt erst liegen; wer dann noch danebensteht, greift wieder zu
        g.Server.SetBlocks([.. new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.SelectMany(d => new[] { (g.Feet.Offset(d.Item1, 0, d.Item2), BlockIds.Granite), (g.Feet.Offset(d.Item1, 1, d.Item2), BlockIds.Granite) })]);
        g.Wait(() => g.Block(g.Feet.Offset(1, 1, 0)) == BlockIds.Granite && g.Block(g.Feet.Offset(0, 1, -1)) == BlockIds.Granite, "eine enge Kammer: Es kann nicht wegrollen");
        Healthy();
        g.Chats.Clear();
        g.Server.SetSlotForTest("Anna", 25, Hot(Iron, 1300));
        g.Wait(() => g.Heard.Contains(Sound.Scorch), "der erste Griff");
        g.Idle(1700);
        Assert.Equal(1, g.Heard.Count(h => h == Sound.Scorch), "erst einmal Ruhe");
        g.Wait(() => g.Heard.Count(h => h == Sound.Scorch) == 2, "dann wieder", 5000);
        g.Idle(300);
        Assert.True(g.Lying(Iron) == 1 && g.Carries(Iron) == 2 && g.Chats.Count(c => c == TooHot) <= 1, "immer noch ein Barren, gesagt wird es selten");
        g.Server.ClearLyingForTest();

        // Eine frisch geschmiedete Zange ist selbst heiß und taugt noch nicht
        Assert.True(!Tongs.Ready(Hot(ItemIds.SteelTongs, 900)) && Tongs.Ready(new ItemStack(ItemIds.SteelTongs, 1)) && !Tongs.Ready(ItemStack.Empty), "heiße Zange");
        Assert.True(Tongs.Ready(new ItemStack(ItemIds.WoodTongs, 1), ItemStack.Empty) && Tongs.Ready(ItemStack.Empty, new ItemStack(ItemIds.WoodTongs, 1)) && !Tongs.Ready(ItemStack.Empty, ItemStack.Empty), "in jeder Hand");
    }

    [Test]
    public static void WithoutItsTongsHotMetalFalls()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var g = new Game(dir))
            {
                var tongs = new ItemStack(ItemIds.SteelTongs, 1);
                void Carry(ItemStack main, ItemStack off)
                {
                    g.Server.ClearInventoryForTest("Anna");
                    g.Server.ClearLyingForTest();
                    g.Server.SetHealthForTest("Anna", 15);
                    g.Server.SetOffHandForTest("Anna", off);
                    g.Hold(main);
                    g.Server.SetSlotForTest("Anna", 25, Hot(Iron, 1300, 4));
                    g.Wait(() => g.Have(Iron) == 4 && g.Anna.OffHand.Id == off.Id && g.Anna.Stats!.Health > 14.9f, "getragen");
                }
                void Falls(string what)
                {
                    g.Wait(() => g.Lying(Iron) == 4 && g.Have(Iron) == 0 && g.Anna.Stats!.Health < 14, what + ": alles fällt", 4000);
                    Assert.True(g.Anna.Stats!.Health >= 15 - Tongs.BurnPerGrip - 0.1f, what + ": ein Griff");
                }

                // Sie nutzt sich ab, in welcher Hand sie auch steckt; zerbricht sie, fällt das Heiße
                ItemStack Worn() => new(ItemIds.WoodTongs, 1, ItemRegistry.Get(ItemIds.WoodTongs).Durability - 3);
                foreach (bool main in new[] { true, false })
                {
                    g.Chats.Clear();
                    Carry(main ? Worn() : ItemStack.Empty, main ? ItemStack.Empty : Worn());
                    g.Wait(() => g.Chats.Any(c => c.Contains("Holzzange ist zerbrochen")), "die Zange zerbricht", 8000);
                    Falls("zerbrochen");
                }

                // Weggelegt: ein anderes Feld gewählt, aus der Hand geworfen, aus der Nebenhand geholt
                Carry(tongs, ItemStack.Empty);
                g.Anna.SwapHands();
                g.Wait(() => g.Anna.OffHand.Id == ItemIds.SteelTongs, "Taste X");
                g.Anna.SwapHands();
                g.Wait(() => g.Anna.OffHand.IsEmpty, "und zurück");
                Assert.True(g.Have(Iron) == 4 && g.Anna.Stats!.Health > 14.9f, "von Hand zu Hand macht nichts");
                g.Anna.SelectSlot(4);
                Falls("anderes Feld");
                Carry(tongs, ItemStack.Empty);
                g.Anna.Drop(true);
                Falls("weggeworfen");
                Carry(ItemStack.Empty, tongs);
                g.Anna.ClickSlot(SlotArea.OffHand, 0, 0);
                Falls("auf den Mauszeiger genommen");
                g.Anna.CloseInventory();

                // Am Mauszeiger und im Handwerksraster; Schließen verdoppelt nichts
                Carry(ItemStack.Empty, tongs);
                g.Anna.ClickSlot(SlotArea.Inventory, 25, 0);
                g.Wait(() => g.Anna.Cursor.Count == 4, "am Mauszeiger");
                g.Anna.ClickSlot(SlotArea.Grid, 0, 1);
                g.Wait(() => g.Anna.Cursor.Count == 3, "einer im Raster");
                g.Server.SetOffHandForTest("Anna", ItemStack.Empty);
                Falls("Mauszeiger und Raster");
                g.Anna.CloseInventory();
                g.Idle(300);
                Assert.True(g.Lying(Iron) == 4 && g.Carries(Iron) == 0, "nichts verdoppelt");

                // Hinausgeworfen mit Heißem am Mauszeiger
                Carry(ItemStack.Empty, tongs);
                g.Anna.ClickSlot(SlotArea.Inventory, 25, 0);
                g.Wait(() => g.Anna.Cursor.Count == 4, "wieder am Mauszeiger");
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => g.Have(Iron) == 4 && g.Anna.OffHand.Id == ItemIds.SteelTongs, "nach dem Neustart im Gepäck, mit der Zange");
                Assert.Equal(0, g.Lying(Iron), "und nicht noch einmal am Boden");

                // Wer stirbt, verliert es einmal
                g.Server.HurtPlayerForTest("Anna", 100);
                g.Wait(() => g.Anna.IsDead, "tot");
                g.Idle(300);
                Assert.Equal(4, g.Server.CountForTest(Iron), "beim Tod bleibt die Menge gleich, auch in der Tasche am Boden");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void WaterCoolsWhatFallsInAndWhatIsDipped()
    {
        using var g = new Game();
        BlockPos pool = g.Feet.Offset(3, -1, 0), barrel = g.Feet.Offset(-2, 0, 0), flume = g.Feet.Offset(0, 0, -3), tank = g.Feet.Offset(-2, 0, -2);
        g.Set((pool, BlockIds.Water), (barrel, BlockIds.Barrel), (tank, BlockIds.Tank), (tank.Offset(0, 1, 0), BlockIds.TankTop));
        g.Tongs(true);

        // Hineingeworfen: nach ein bis zwei Sekunden kalt, es zischt einmal
        g.Server.DropItemForTest(pool.Center + new Vec3d(0, 0.6, 0), Hot(Steel, 1200));
        g.Wait(() => g.Heard.Contains(Sound.HissLong), "es zischt", 4000);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        g.Wait(() => g.Server.LyingForTest().Any(x => x.Item.Id == Steel && Heat.Of(x.Item) <= Heat.Ambient), "kalt", 4000);
        Assert.True(watch.Elapsed.TotalSeconds is > 0.3 and < 3, $"kalt nach {watch.Elapsed.TotalSeconds:0.0} s");
        g.Idle(500);
        Assert.Equal(1, g.Heard.Count(h => h == Sound.HissLong), "ein Zischen");
        // Wer im Wasser steht und ohne Zange zugreift, taucht es ein und verbrennt sich nicht
        g.Tongs(false);
        g.Set((g.Feet, BlockIds.Water));
        g.Server.SetHealthForTest("Anna", 15);
        g.Server.SetSlotForTest("Anna", 25, Hot(Iron, 1200, 3));
        g.Wait(() => g.Anna.Inventory[25] is { Count: 3 } cold && cold.Id == Iron && Heat.Of(cold) <= Heat.Ambient, "im Wasser gleich kalt, auch im Rucksack", 4000);
        Assert.True(g.Anna.Stats!.Health > 14.9f && !g.Heard.Contains(Sound.Scorch), "ohne Schaden");
        g.Set((g.Feet, BlockIds.Air));
        g.Server.SetSlotForTest("Anna", 25, ItemStack.Empty);
        g.Tongs(true);
        // Zum Vergleich an Land
        g.Server.DropItemForTest(g.Feet.Offset(4, 0, 4).Center, Hot(Iron, 1200));
        g.Idle(2500);
        Assert.True(g.Server.LyingForTest().Any(x => x.Item.Id == Iron && Heat.Of(x.Item) > 1000), "an Land bleibt es heiß");

        // Rechtsklick: Wasser, Fass (kostet einen Liter), Rinne, Tank
        void Dip(string what, BlockPos at, ItemStack stack)
        {
            g.Heard.Clear();
            g.Hold(stack);
            g.Anna.UseBlock(at);
            g.Wait(() => g.Anna.Inventory[0].Id == stack.Id && Heat.Of(g.Anna.Inventory[0]) <= Heat.Ambient && g.Heard.Contains(Sound.HissLong), what + ": sofort kalt", 4000);
        }
        Dip("Grund unter Wasser", pool.Offset(0, -1, 0), Hot(Iron, 1100));
        Dip("Wasser", pool, Hot(Iron, 1100, 3));
        g.Server.PutInContainerForTest(barrel, Barrels.LiquidSlot, new ItemStack(ItemIds.WaterLiquid, 2));
        Dip("Fass", barrel, Hot(SteelSword, 870));
        Assert.True(g.Slot(barrel, Barrels.LiquidSlot).Count == 1 && Hardening.StateOf(g.Anna.Inventory[0]) == HardState.Brittle, "ein Liter weniger, die Klinge ist hart");
        Dip("Fass, letzter Liter", barrel, Hot(Iron, 900));
        Assert.True(g.Slot(barrel, Barrels.LiquidSlot).IsEmpty, "leer");
        g.Hold(Hot(Iron, 900));
        g.Anna.UseBlock(barrel);
        g.Idle(600);
        Assert.True(Heat.Of(g.Anna.Inventory[0]) > 700, "ein leeres Fass kühlt nichts");
        g.Anna.CloseInventory();
        g.Server.PutInContainerForTest(barrel, Barrels.LiquidSlot, new ItemStack(ItemIds.MilkLiquid, 5));
        g.Hold(Hot(Iron, 900));
        g.Anna.UseBlock(barrel);
        g.Idle(600);
        Assert.True(Heat.Of(g.Anna.Inventory[0]) > 700 && g.Slot(barrel, Barrels.LiquidSlot).Count == 5, "Milch auch nicht");
        g.Anna.CloseInventory();
        g.Heard.Clear();
        g.Hold(Hot(Iron, 1100));
        g.Wait(() =>
        {
            g.Server.SetBlocks((flume, BlockIds.FlumeWet)); // ohne Schöpfrad läuft sie gleich wieder leer
            g.Anna.UseBlock(flume);
            return Heat.Of(g.Anna.Inventory[0]) <= Heat.Ambient && g.Heard.Contains(Sound.HissLong);
        }, "Holzrinne: sofort kalt", 4000);
        g.Server.PutInContainerForTest(tank, Stainless.TankSlot, new ItemStack(ItemIds.WaterLiquid, 30));
        Dip("Tank", tank, Hot(Iron, 1100));
        Assert.Equal(29, g.Slot(tank, Stainless.TankSlot).Count, "ein Liter aus dem Tank");

        // Der Tiegel erstarrt, das Metall bleibt; kaltes Werkzeug und Kaltes überhaupt lässt der Klick in Ruhe
        g.Hold(Casting.Molten(Metal.Bronze, 60, 1100));
        g.Anna.UseBlock(pool);
        g.Wait(() => Casting.Unpack(g.Anna.Inventory[0].Data) is { Metal: Metal.Bronze, Units: 60, Temperature: < 40 }, "Bronze im Tiegel erstarrt");
        g.Heard.Clear();
        g.Hold(new ItemStack(SteelSword, 1));
        g.Anna.UseBlock(pool);
        g.Idle(400);
        Assert.True(!g.Heard.Contains(Sound.HissLong) && g.Anna.Inventory[0] == new ItemStack(SteelSword, 1), "Kaltes zischt nicht");
        // Ein leerer Eimer schöpft wie zuvor
        g.Hold(new ItemStack(ItemIds.Bucket, 1));
        g.Anna.UseBlock(pool.Offset(0, -1, 0));
        g.Wait(() => g.Anna.Inventory[0].Id == ItemIds.BucketWater, "der Eimer schöpft");

        // Selbst im Wasser: das gehaltene Stück wird kalt, das im Rucksack nicht
        g.Set((g.Feet, BlockIds.Water));
        g.Server.SetSlotForTest("Anna", 20, Hot(Iron, 1100));
        g.Server.SetSlotForTest("Anna", 0, Hot(SteelSword, 870));
        g.Anna.SelectSlot(0);
        g.Wait(() => g.Anna.Inventory[0].Id == SteelSword && Heat.Of(g.Anna.Inventory[0]) <= Heat.Ambient && Hardening.StateOf(g.Anna.Inventory[0]) == HardState.Brittle, "im Wasser stehend abgeschreckt", 4000);
        Assert.True(Heat.Of(g.Anna.Inventory[20]) > 700, "der Rucksack bleibt trocken");
    }

    [Test]
    public static void RainAndSnowCoolFaster()
    {
        using var g = new Game();
        BlockPos open = g.Feet.Offset(3, 0, 3), roofed = g.Feet.Offset(-3, 0, 3), snow = g.Feet.Offset(3, 0, -3);
        TestSite.ClearSky(g.Server, g.Anna, g.Feet, g.Pump); // ein Baum am Startpunkt hielte den Regen ab
        // Zu warm zum Schneien, zu kalt zum Tauen: sonst taute die Schicht unter dem Stück manchmal weg, bevor es abgekühlt ist
        g.Server.AirTemperatureForTest = (Weather.SnowBelow + Weather.MeltAbove) / 2;
        g.Set((roofed.Offset(0, 2, 0), BlockIds.Granite), (snow, BlockIds.SnowLayer));
        // Genau gleich viele Takte für jedes Stück: In gleicher echter Zeit rechnet der Server auf einem vollen Rechner einmal mehr und einmal weniger.
        // Ganze Sekunden, weil die Wärme nur jede Sekunde rechnet: sonst bekäme ein Stück vier Schritte und das nächste fünf
        void Run(double seconds) { for (int i = 0; i < seconds * GameServer.TicksPerSecond; i++) g.Server.StepForTest(); }
        double After(BlockPos at)
        {
            double t = 0;
            g.Server.HoldForTest(() =>
            {
                g.Server.DropItemForTest(at.Center, Hot(Iron, 1200));
                Run(4);
                t = g.Server.LyingForTest().Where(x => (x.At - at.Center).Length < 1.5).Max(x => Heat.Of(x.Item));
            });
            return t;
        }
        double dry = After(open.Offset(-1, 0, 0));
        g.Server.WeatherForce = WeatherForce.Rain;
        g.Server.HoldForTest(() => Run(0.3));
        double wet = After(open), under = After(roofed), white = After(snow);
        Assert.True(wet < dry - 20, $"Regen: {wet:0} °C statt {dry:0} °C");
        Assert.True(System.Math.Abs(under - dry) < 20, $"unter Dach: {under:0} °C wie im Trockenen {dry:0} °C");
        Assert.True(white < wet - 30, $"auf Schnee: {white:0} °C");
    }

    [Test]
    public static void ForgedQuenchedTemperedAndKept()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos anvil, forge, barrel, fire, chest;
            using (var g = new Game(dir, fireSpeed: 4))
            {
                (anvil, forge, barrel, fire, chest) = (g.Feet.Offset(2, 0, 0), g.Feet.Offset(-2, 0, 0), g.Feet.Offset(0, 0, 2), g.Feet.Offset(2, 0, 2), g.Feet.Offset(-2, 0, 2));
                g.Set((anvil, BlockIds.Anvil), (forge, BlockIds.Forge), (barrel, BlockIds.Barrel), (fire, BlockIds.Campfire), (chest, BlockIds.Chest));
                g.Server.PutInContainerForTest(barrel, Barrels.LiquidSlot, new ItemStack(ItemIds.WaterLiquid, 10));
                g.Tongs(true);

                // Schmieden bis auf den letzten Schlag; ohne Zange bleibt das heiße Schwert auf dem Amboss liegen
                var recipe = Forging.For(Steel).First(r => r.Output.Id == SteelSword);
                g.Hold(Hot(Steel, 1300));
                g.Anna.UseBlock(anvil);
                g.Wait(() => g.Anna.Smith is not null, "Vorlagenwahl");
                g.Anna.SmithAction(SmithActionKind.Select, anvil, recipe: recipe.Id);
                g.Wait(() => g.Anna.PieceOn(anvil) is not null, "Vorlage gewählt");
                g.Hold(new ItemStack(Metals.Tool(Metal.Bronze, MetalTool.Hammer), 1), 1);
                var plan = SmithSolver.Plan(g.Anna.PieceOn(anvil)!);
                Assert.True(!plan[^1].AddIngot, "der letzte Zug ist ein Schlag");
                if (plan.Any(m => m.AddIngot)) g.Server.SetSlotForTest("Anna", 5, Hot(Steel, 1300, 3));
                g.Server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Heat.With(g.Anna.Anvils[anvil].Item, 1200));
                foreach (var m in plan.Take(plan.Count - 1)) g.Anna.SmithMove(anvil, m);
                g.Idle(300);
                g.Server.SetSlotForTest("Anna", 5, ItemStack.Empty);
                g.Tongs(false);
                g.Server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Heat.With(g.Anna.Anvils[anvil].Item, 1200));
                g.Anna.SmithMove(anvil, plan[^1]);
                ushort blade = Selfcraft.Core.Content.ToolHeads.HeadOf(SteelSword); // vom Amboss kommt nur die Klinge
                g.Wait(() => g.Slot(anvil, ContainerRules.AnvilInputSlot).Id == blade, "fertig, es liegt heiß auf dem Amboss");
                Assert.True(g.Have(blade) == 0 && Heat.Of(g.Slot(anvil, ContainerRules.AnvilInputSlot)) > 900 && g.Server.SmithPieceCount == 0, "niemand hat es angefasst");
                g.Tongs(true);
                g.Hold(ItemStack.Empty);
                g.Anna.UseBlock(anvil);
                g.Wait(() => g.Have(blade) == 1 && !g.Anna.Anvils.ContainsKey(anvil), "mit der Zange heruntergenommen");
                Assert.Equal(HardState.Plain, Hardening.StateOf(g.Anna.Inventory.Snapshot().First(x => x.Id == blade)), "ungehärtet");

                // Wieder erhitzen: im Fenster der Esse hinein; mit der Zange heraus, wenn es orange glüht
                g.Server.ClearInventoryForTest("Anna");
                g.Server.SetSlotForTest("Anna", 14, new ItemStack(SteelSword, 1, 40));
                g.Tongs(true);
                g.Wait(() => g.Have(SteelSword) == 1, "kaltes Schwert");
                g.Anna.UseBlock(forge);
                g.Wait(() => g.Anna.Container?.Kind == ContainerKind.Forge, "Esse offen");
                g.Anna.ClickSlot(SlotArea.Inventory, 14, 2);
                g.Wait(() => g.Slot(forge, ContainerRules.ForgeHeatSlot).Id == SteelSword, "Schwert im Feld „Erhitzen“");
                g.Anna.CloseInventory();
                g.Wait(() =>
                {
                    g.Server.SetFireTemperatureForTest(forge, 900);
                    return Heat.Of(g.Slot(forge, ContainerRules.ForgeHeatSlot)) > 840;
                }, "es glüht orange", 60000);
                Assert.True(g.Server.FurnaceInfoForTest(forge)!.Contains("glüht orange"), g.Server.FurnaceInfoForTest(forge)!);
                g.Hold(ItemStack.Empty);
                g.Anna.UseBlock(forge);
                g.Wait(() => g.Anna.Inventory[0].Id == SteelSword, "mit der Zange aus der Esse");
                g.Anna.UseBlock(barrel);
                g.Wait(() => Hardening.StateOf(g.Anna.Inventory[0]) == HardState.Brittle && Heat.Of(g.Anna.Inventory[0]) <= Heat.Ambient, "abgeschreckt: hart und spröde");
                Assert.True(g.Slot(barrel, Barrels.LiquidSlot).Count == 9 && !Hardening.IsCracked(g.Anna.Inventory[0]) && g.Anna.Inventory[0].Data is > 0 and < 40, "ein Liter, keine Risse, im Verhältnis abgenutzt");

                // Anlassen auf der Feuerstelle: Umschalt+Rechtsklick legt es hinein, über Holz wird es gehärtet und bleibt es
                var hard = g.Anna.Inventory[0];
                g.Server.LightCampfireForTest(fire);
                g.Wait(() => g.Block(fire) == BlockIds.CampfireLit, "Holzfeuer");
                g.Anna.UseBlock(fire, sneak: true);
                g.Wait(() => g.Slot(fire, ContainerRules.InputSlot).Id == SteelSword && g.Anna.Inventory[0].IsEmpty, "auf dem Feuer");
                g.Wait(() => Hardening.TemperOf(g.Slot(fire, ContainerRules.InputSlot)) > 0.1, "es läuft an", 90000);
                Assert.True(g.Server.FurnaceInfoForTest(fire)!.Contains("läuft"), g.Server.FurnaceInfoForTest(fire)!);
                g.Wait(() => Hardening.StateOf(g.Slot(fire, ContainerRules.InputSlot)) == HardState.Hardened, "gehärtet", 90000);
                g.Idle(3000);
                Assert.Equal(HardState.Hardened, Hardening.StateOf(g.Slot(fire, ContainerRules.InputSlot)), "über Holz bleibt es gehärtet");
                g.Tongs(false);
                g.Anna.UseBlock(fire);
                g.Wait(() => g.Anna.Container?.Kind == ContainerKind.Campfire, "Feuerstelle offen");
                g.Anna.ClickSlot(SlotArea.Container, ContainerRules.InputSlot, 2);
                g.Wait(() => g.Have(SteelSword) == 1, "so warm fasst man es auch ohne Zange an");
                var done = g.Anna.Inventory.Snapshot().First(x => x.Id == SteelSword);
                Assert.True(Hardening.StateOf(done) == HardState.Hardened && ItemRegistry.Describe(done).Contains("Stahlschwert, gehärtet") && done.Data > hard.Data, ItemRegistry.Describe(done));
                g.Anna.CloseInventory();

                // Ungehärtetes, Barren und Kupfer nimmt die Feuerstelle nicht
                foreach (ushort id in new[] { SteelSword, Steel, Metals.Tool(Metal.Copper, MetalTool.Sword) })
                    Assert.True(!new BlockContainer(fire, ContainerKind.Campfire).AcceptsHere(ContainerRules.InputSlot, new ItemStack(id, 1)), ItemRegistry.Get(id).Name);
                foreach (var kind in new[] { ContainerKind.Campfire, ContainerKind.Oven })
                    Assert.True(new BlockContainer(fire, kind).CanInsert(Hard(SteelSword)), $"{kind} nimmt hartes zum Anlassen");

                // Eins in die Truhe, eins in der Hand abnutzen, eins auf den Boden
                g.Server.PutInContainerForTest(chest, 0, Done(SteelPick));
                g.Server.PutInContainerForTest(chest, 1, Hard(IronHammer, cracked: true));
                g.Server.ClearInventoryForTest("Anna");
                g.Set((g.Feet.Offset(1, 0, -1), BlockIds.Granite));
                g.Hold(Done(SteelPick));
                g.Anna.RequestBreak(g.Feet.Offset(1, 0, -1));
                g.Wait(() => g.Anna.Inventory[0].Data > 0, "abgenutzt");
                Assert.Equal(HardState.Hardened, Hardening.StateOf(g.Anna.Inventory[0]), "Abnutzen lässt es gehärtet");
                g.Hold(Done(IronSword), 3);
                g.Anna.Drop(true);
                g.Wait(() => g.Server.LyingForTest().Any(x => x.Item == Done(IronSword)), "am Boden wie in der Hand");
                g.Server.DropItemForTest(g.Anna.StartPosition + new Vec3d(0, 0.3, 0), Done(IronSword));
                g.Wait(() => g.Have(IronSword) == 1, "aufgehoben");
                Assert.True(g.Anna.Inventory.Snapshot().Any(x => x == Done(IronSword)), "gehärtet wie zuvor");
                g.Idle(300);
            }
            using (var g = new Game(dir))
            {
                Assert.True(g.Slot(chest, 0) == Done(SteelPick) && g.Slot(chest, 1) == Hard(IronHammer, cracked: true), "die Truhe hat beides behalten");
                g.Wait(() => g.Have(IronSword) >= 1, "Gepäck geladen"); // das zweite lag nebenan
                Assert.True(g.Anna.Inventory.Snapshot().Any(x => x == Done(IronSword)) && g.Anna.Inventory.Snapshot().Any(x => x.Id == SteelPick && x.Data > 0 && Hardening.StateOf(x) == HardState.Hardened), "auch im Gepäck");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    /// <summary>Die Fehlwege auf dem Server: zu kalt, zu heiß, ohne Anlassen, zu heiß angelassen, von vorn.</summary>
    [Test]
    public static void WhatGoesWrongCanBeDoneAgain()
    {
        using var g = new Game(fireSpeed: 6);
        BlockPos pool = g.Feet.Offset(3, -1, 0), forge = g.Feet.Offset(-2, 0, 0), stove = g.Feet.Offset(0, 0, 3);
        g.Set((pool, BlockIds.Water), (forge, BlockIds.Forge), (stove, BlockIds.ClayOven));
        g.Tongs(true);
        ItemStack Dip(ItemStack s)
        {
            g.Hold(s);
            g.Anna.UseBlock(pool);
            g.Wait(() => g.Anna.Inventory[0].Id == s.Id && Heat.Of(g.Anna.Inventory[0]) <= Heat.Ambient, "abgekühlt");
            return g.Anna.Inventory[0];
        }
        Assert.Equal(new ItemStack(SteelSword, 1), Dip(Hot(SteelSword, 600)), "zu kalt abgeschreckt: wie vorher");
        g.Heard.Clear();
        var cracked = Dip(Hot(SteelSword, 1250));
        Assert.True(Hardening.IsCracked(cracked) && Hardening.StateOf(cracked) == HardState.Brittle, "zu heiß: hart, aber rissig");
        g.Wait(() => g.Heard.Contains(Sound.QuenchCrack), "man hört den Riss");

        // Hineingeworfen wird es genauso hart
        g.Hold(ItemStack.Empty);
        g.Server.DropItemForTest(pool.Center + new Vec3d(0, 0.4, 0), Hot(SteelPick, 880));
        g.Wait(() => g.Server.LyingForTest().Any(x => x.Item.Id == SteelPick && Heat.Of(x.Item) <= Heat.Ambient && x.Item == Hard(SteelPick)) || g.Anna.Inventory.Snapshot().Any(x => x == Hard(SteelPick)), "im Wasser hart geworden");

        // In der Glut der Esse geht die Härte verloren, dann lässt es sich neu härten
        g.Server.PutInContainerForTest(forge, ContainerRules.ForgeHeatSlot, Done(SteelSword));
        g.Wait(() =>
        {
            g.Server.SetFireTemperatureForTest(forge, 870);
            return Heat.Of(g.Slot(forge, ContainerRules.ForgeHeatSlot)) > 820;
        }, "glüht wieder", 60000);
        Assert.Equal(HardState.Plain, Hardening.StateOf(g.Slot(forge, ContainerRules.ForgeHeatSlot)), "die Härte ist weg");
        Assert.True(Hardening.StateOf(Dip(g.Slot(forge, ContainerRules.ForgeHeatSlot))) == HardState.Brittle, "und wieder hart");
        g.Server.PutInContainerForTest(forge, ContainerRules.ForgeHeatSlot, ItemStack.Empty);

        // Niedrige Glut der Esse und Backofen lassen ebenso an
        g.Server.PutInContainerForTest(forge, ContainerRules.ForgeHeatSlot, Hard(IronSword));
        g.Wait(() =>
        {
            g.Server.SetFireTemperatureForTest(forge, 300);
            return Hardening.StateOf(g.Slot(forge, ContainerRules.ForgeHeatSlot)) == HardState.Hardened;
        }, "in niedriger Glut angelassen", 60000);
        g.Hold(Hard(IronHammer));
        g.Anna.UseBlock(stove, sneak: true);
        g.Wait(() => g.Slot(stove, Baking.FirstSlot).Id == IronHammer, "im Backofen");
        g.Wait(() =>
        {
            g.Server.HeatOvenForTest(stove, 600);
            return Hardening.StateOf(g.Slot(stove, Baking.FirstSlot)) == HardState.Hardened;
        }, "im Backofen angelassen", 60000);

        // Der Schmiedehammer in der Hand bleibt beim Rechtsklick auf die Esse in der Hand
        g.Server.PutInContainerForTest(forge, ContainerRules.ForgeHeatSlot, ItemStack.Empty);
        g.Hold(new ItemStack(IronHammer, 1));
        g.Anna.UseBlock(forge);
        g.Wait(() => g.Anna.Container?.Kind == ContainerKind.Forge, "das Fenster geht auf");
        Assert.Equal(IronHammer, g.Anna.Inventory[0].Id, "der Hammer liegt nicht im Feuer");
    }
}
