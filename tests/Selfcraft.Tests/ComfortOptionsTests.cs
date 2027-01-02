using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Painting;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Lautstärke je Art, Geräusche als Text, Farbhilfe, Fadenkreuz, Chatverlauf, angeheftete Rezepte und die Grenzen der Fotokamera.</summary>
public static class ComfortOptionsTests
{
    private static IEnumerable<Sound> All => Enum.GetValues<Sound>().Where(s => s != Sound.None);

    // ---------------- Klang ----------------

    [Test]
    public static void EverySoundHasExactlyOneSlider()
    {
        var groups = Enum.GetValues<SoundGroup>();
        var sliders = groups.Select(Sounds.SliderOf).ToList();
        Assert.Equal(groups.Length, sliders.Distinct().Count(), "je Gruppe ein eigener Regler");
        Assert.True(sliders.All(GameOptions.All.Contains) && !sliders.Contains(GameOptions.MasterVolume) && !sliders.Contains(GameOptions.MusicVolume), "und er steht im Fenster");
        foreach (var s in All) Assert.True(groups.Contains(Sounds.GroupOf(s)), $"{s}");
        foreach (var g in groups) Assert.True(All.Any(s => Sounds.GroupOf(s) == g), $"{g}: leer");
        foreach (var (sound, group) in new[]
                 {
                     (Sound.LoopRain, SoundGroup.Weather), (Sound.LoopHail, SoundGroup.Weather), (Sound.Thunder, SoundGroup.Weather), (Sound.LoopStream, SoundGroup.Nature), (Sound.BirdFinch, SoundGroup.Nature),
                     (Sound.CallBear, SoundGroup.Beasts), (Sound.HeavyStep, SoundGroup.Beasts), (Sound.HoofStep, SoundGroup.Beasts), (Sound.LoopValve, SoundGroup.Machines),
                     (Sound.StepMetal, SoundGroup.World), (Sound.WoodTap, SoundGroup.Handling),
                 })
            Assert.Equal(group, Sounds.GroupOf(sound), $"{sound}");
        Assert.Equal(SoundGroup.Weapons, Sounds.GroupOf(Sound.Thunder, placed: true), "Donner an einem Ort ist eine Sprengung");
    }

    [Test]
    public static void OldNatureVolumeStillSetsTheWeather()
    {
        var old = new Dictionary<string, double> { ["nature"] = 0.4 };
        var values = OptionValues.Read((section, key) => section == "audio" && old.TryGetValue(key, out double v) ? v : null);
        Assert.True(values.Float(GameOptions.NatureVolume) == 0.4f && values.Float(ComfortOptions.WeatherVolume) == 0.4f, "beide Teile so leise wie vorher");
    }

    [Test]
    public static void EverySoundHasACaptionOrIsSilentOnPurpose()
    {
        var without = All.Where(s => new[] { true, false }.Any(placed => SoundCaptions.Of(s, placed) is not { Length: < 40 })).ToList();
        Assert.True(without.Count == 0, $"{without.Count} fehlen in SoundCaptions: {string.Join(", ", without)}");
        Assert.True(SoundCaptions.Of(Sound.Thunder, false) != SoundCaptions.Of(Sound.Thunder), "Donner und Sprengung");
        Assert.True(SoundCaptions.IsDanger(Sound.BearGrowl) && !SoundCaptions.IsDanger(Sound.CallChicken), "Gefahr steht in Rot");
        Assert.True(All.Where(s => s is >= Sound.WoodTap and <= Sound.ItemClay).All(s => SoundCaptions.Of(s) == ""), "das Fenster selbst steht nie da");
    }

    [Test]
    public static void CaptionsPointToTheRightSide()
    {
        // Blick nach −Z (yaw 0), rechts ist +X; so rechnet auch Hunting.Direction
        var ahead = Hunting.Direction(0, 0);
        Assert.Equal(CueSide.Ahead, SoundCaptions.SideOf(ahead * 10, 0), "vorn");
        Assert.Equal(CueSide.Behind, SoundCaptions.SideOf(ahead * -10, 0), "hinten");
        Assert.Equal(CueSide.Right, SoundCaptions.SideOf(new Vec3d(10, 0, 0), 0), "rechts");
        Assert.Equal(CueSide.Left, SoundCaptions.SideOf(new Vec3d(-10, 0, 0), 0), "links");
        Assert.Equal(CueSide.Right, SoundCaptions.SideOf(new Vec3d(-10, 0, 0), System.Math.PI), "umgedreht: links wird rechts");
        Assert.Equal(CueSide.Above, SoundCaptions.SideOf(new Vec3d(1, 9, 0), 0), "oben");
        Assert.Equal(CueSide.Below, SoundCaptions.SideOf(new Vec3d(1, -9, 0), 0), "unten");
        var rain = new SoundCueList();
        rain.Add(Sound.LoopRain, null, 0, 1, placed: false);
        Assert.Equal(CueSide.None, rain.Cues.Single().Side, "von überall");
    }

    [Test]
    public static void CaptionsStayShortAndVanish()
    {
        var list = new SoundCueList();
        Sound[] many = [Sound.CallBear, Sound.CallChicken, Sound.CallPig, Sound.CallSheep, Sound.CallCattle, Sound.CallWolf, Sound.CallDuck];
        foreach (var s in many) list.Add(s, new Vec3d(8, 0, 0), 0, 1, placed: true);
        Assert.Equal(SoundCueList.Most, list.Cues.Count, "nie mehr Zeilen");
        list.Clear();
        for (int i = 0; i < 5; i++) list.Add(Sound.CallPig, new Vec3d(8, 0, 0), 0, 1 + i * 0.1, placed: true);
        Assert.Equal(1, list.Cues.Count, "dasselbe von derselben Seite steht einmal da");
        list.Tick(60);
        Assert.Equal(0, list.Cues.Count, "und verschwindet");
        list.Add(Sound.WoodTap, null, 0, 61, placed: false);
        Assert.Equal(0, list.Cues.Count, "Bedienung bleibt stumm");
    }

    // ---------------- Farbhilfe und Fadenkreuz ----------------

    [Test]
    public static void ColorAidPullsConfusedColorsApart()
    {
        static double Apart((float R, float G, float B) a, (float R, float G, float B) b) => System.Math.Sqrt(System.Math.Pow(a.R - b.R, 2) + System.Math.Pow(a.G - b.G, 2) + System.Math.Pow(a.B - b.B, 2));
        // je Schwäche zwei Farben, die für sie fast gleich aussehen
        var pairs = new[]
        {
            (ComfortOptions.RedWeak, (0.45f, 0.05f, 0.05f), (0.06f, 0.11f, 0.04f)), (ComfortOptions.GreenWeak, (0.35f, 0.08f, 0.05f), (0.08f, 0.2f, 0.05f)),
            (ComfortOptions.BlueWeak, (0.1f, 0.35f, 0.5f), (0.1f, 0.42f, 0.25f)),
        };
        foreach (var (aid, a, b) in pairs)
        {
            double before = Apart(ColorAidMath.See(aid, a), ColorAidMath.See(aid, b));
            double last = before;
            foreach (float strength in new[] { 0.5f, 1 })
            {
                var m = ColorAidMath.Matrix(aid, strength);
                double after = Apart(ColorAidMath.See(aid, ColorAidMath.Times(m, a)), ColorAidMath.See(aid, ColorAidMath.Times(m, b)));
                Assert.True(after > last, $"Schwäche {aid}, Stärke {strength}: {last:0.000} → {after:0.000}");
                last = after;
            }
            Assert.True(last > before * 1.3, $"Schwäche {aid}: deutlich besser ({before:0.000} → {last:0.000})");
            var grey = ColorAidMath.Times(ColorAidMath.Matrix(aid, 1), (0.5f, 0.5f, 0.5f));
            Assert.True(Apart(grey, (0.5f, 0.5f, 0.5f)) < 0.02, "Grau bleibt grau");
        }
        Assert.True(ColorAidMath.Matrix(ComfortOptions.NoAid, 1).SequenceEqual(new float[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 }), "aus: nichts ändert sich");
        Assert.True(ComfortOptions.ColorAid.Default == 0 && ComfortOptions.SoundTexts.Default == 0, "beide Hilfen sind ab Werk aus");
    }

    [Test]
    public static void CrossShapesAreCenteredAndDiffer()
    {
        var seen = new HashSet<string>();
        for (int shape = 0; shape < ComfortOptions.CrossShape.Steps.Length; shape++)
        {
            var sheet = Glyphs.Cross(shape);
            Assert.Equal(shape == ComfortOptions.CrossNone, sheet is null, $"Form {shape}");
            if (sheet is null) continue;
            var big = Glyphs.Bigger(sheet, 3);
            Assert.True(big.W == sheet.W * 3 && big.H == sheet.H * 3, $"Form {shape}: dreimal so groß");
            Assert.True(seen.Add(Convert.ToHexString(sheet.Rgba())), $"Form {shape} sieht aus wie eine andere");
        }
        Assert.Equal(ComfortOptions.CrossColors.Length, ComfortOptions.CrossColor.Steps.Length, "zu jeder Stufe eine Farbe");
    }

    // ---------------- Chat ----------------

    [Test]
    public static void ChatScrollsBackAndStaysThere()
    {
        var chat = new ChatScroll(10, 30);
        for (int i = 0; i < 25; i++) chat.Add();
        Assert.Equal((15, 25), chat.Window, "sonst die neuesten");
        Assert.True(chat.Move(8) && chat.Window == (7, 17), "acht Zeilen hinauf");
        chat.Add();
        Assert.True(chat.Window == (7, 17) && chat.Below == 9, "eine neue Zeile schiebt nicht weg, was man liest");
        Assert.True(chat.Move(100) && chat.Window == (0, 10) && !chat.Move(1), "oben ist Schluss");
        for (int i = 0; i < 10; i++) chat.Add();
        Assert.True(chat.Count == 30 && chat.Window.From == 0, "die ältesten fallen weg");
        chat.ToEnd();
        Assert.Equal((20, 30), chat.Window, "wieder unten");
        var few = new ChatScroll(10, 30);
        few.Add();
        Assert.True(!few.Move(3) && few.Window == (0, 1), "wenig Text: nichts zu blättern");
    }

    [Test]
    public static void ArrowUpBringsBackWhatWasTyped()
    {
        var typed = new ChatTyped();
        Assert.True(typed.Older("x") is null && typed.Newer() is null, "noch nichts geschrieben");
        foreach (string line in new[] { "eins", "zwei", "zwei", "  ", "drei" }) typed.Add(line);
        Assert.True(typed.Lines.SequenceEqual(["eins", "zwei", "drei"]), "Leeres und Doppeltes nicht");
        Assert.Equal("drei", typed.Older("angefangen"), "zuerst das letzte");
        Assert.Equal("zwei", typed.Older("drei"), "dann das davor");
        Assert.Equal("eins", typed.Older("zwei"), "bis zum ersten");
        Assert.True(typed.Older("eins") is null, "und nicht weiter");
        Assert.True(typed.Newer() == "zwei" && typed.Newer() == "drei" && typed.Newer() == "angefangen" && typed.Newer() is null, "zurück bis zum Angefangenen");
        for (int i = 0; i < ChatTyped.Kept + 9; i++) typed.Add($"n{i}");
        Assert.Equal(ChatTyped.Kept, typed.Lines.Count, "nicht endlos");
    }

    // ---------------- Rezepte anheften ----------------

    [Test]
    public static void PinnedRecipesCountWhatYouHave()
    {
        var recipe = Recipes.All.First(r => r.Inputs.Contains(ItemIds.Stick) && r.Inputs.Distinct().Count(i => i != 0) >= 2);
        var pin = new RecipePin(recipe);
        var have = new Inventory(10);
        var parts = pin.Parts(have);
        Assert.True(parts.All(p => p.Have == 0 && !p.Enough && p.Need > 0 && p.Name.Length > 0), "nichts da");
        Assert.Equal(parts.Count, parts.Select(p => p.Item).Distinct().Count(), "gleiche Zutaten stehen einmal da");
        have.Add(new ItemStack(ItemIds.Stick, 50));
        Assert.True(pin.Parts(have).Single(p => p.Item == ItemIds.Stick) is { Have: 50, Enough: true }, "50 Stöcke");
        foreach (var p in ItemCatalog.Processes()) Assert.True(new RecipePin(p).Parts(have).All(x => x.Need > 0), RecipePin.KeyOf(p));
    }

    [Test]
    public static void AtMostThreePinsAndTheyAreRemembered()
    {
        var pins = new RecipePins();
        int told = 0;
        pins.Changed += () => told++;
        Assert.True(pins.All.Count == 0 && pins.Write() == "", "von selbst hängt nichts da");
        var wanted = Recipes.All.Take(3).Select(r => new RecipePin(r)).Append(new RecipePin(ItemCatalog.Processes().First())).ToList();
        Assert.True(pins.Toggle(wanted[0]) && pins.Toggle(wanted[3]) && pins.Toggle(wanted[1]) && pins.Full, "drei hängen");
        Assert.True(!pins.Toggle(wanted[2]) && pins.All.Count == RecipePins.Most && told == 3, "ein viertes nicht");
        var again = new RecipePins();
        again.Read(pins.Write() + "\nr gibt es nicht");
        Assert.True(again.All.Select(p => p.Key).SequenceEqual(pins.All.Select(p => p.Key)), "nach dem Laden dieselben");
        again.Read("r quatsch\n\nx");
        Assert.Equal(0, again.All.Count, "Unbekanntes fällt weg");
        Assert.True(!pins.Toggle(wanted[0]) && !pins.Has(wanted[0].Key) && !pins.Full, "ein zweiter Druck löst es");
        var keys = Recipes.All.Select(RecipePin.KeyOf).Concat(ItemCatalog.Processes().Select(RecipePin.KeyOf)).ToList();
        Assert.True(keys.All(k => !k.Contains('\n')), "ein Schlüssel ist eine Zeile");
    }

    // ---------------- Fotokamera ----------------

    /// <summary>Ein Boden bei y &lt; 0 und eine Wand bei x = 5, vier hoch, mit einem Fenster aus nichts bei z = 9.</summary>
    private sealed class Yard : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y < 0 || x == 5 && y < 4 && z != 9 ? BlockIds.Stone : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void PhotoCameraStaysNearAndOutOfWalls()
    {
        var yard = new Yard();
        var eye = new Vec3d(0.5, 1.6, 0.5);
        foreach (bool alone in new[] { true, false })
        {
            var up = PhotoCamera.Move(yard, eye, eye, new Vec3d(0, 100, 0), alone);
            Assert.True((up - eye).Length <= PhotoCamera.Reach(alone) && (up - eye).Length > PhotoCamera.Reach(alone) - 0.3, $"hinauf bis {up.Y}");
            var side = PhotoCamera.Move(yard, eye, eye, new Vec3d(100, 0, 0), alone);
            Assert.True(side.X is > 4 and < 5 - PhotoCamera.Room + 0.01, $"vor der Wand ist Schluss: {side.X}");
            var down = PhotoCamera.Move(yard, eye, eye, new Vec3d(0, -100, 0), alone);
            Assert.True(down.Y is > 0 and < 0.5, $"auf dem Boden auch: {down.Y}");
        }
        // über die Mauer: allein darf man dahinter, mit anderen nicht weiter, als man sieht
        var over = new Vec3d(7.5, 1.6, 0.5);
        Assert.True(PhotoCamera.Fits(yard, eye, over, alone: true) && !PhotoCamera.Fits(yard, eye, over, alone: false), "hinter der Mauer nur allein");
        var slid = PhotoCamera.Move(yard, eye, eye, new Vec3d(6, 0, 3), alone: true);
        Assert.True(slid.X < 5 && slid.Z > 3, $"an der Wand gleitet sie entlang: {slid}");
        var held = PhotoCamera.Hold(yard, eye, over, alone: false);
        Assert.True(held.X < 5 && PhotoCamera.Fits(yard, eye, held, alone: false), "kommt jemand dazu, rückt sie auf die eigene Seite");
        Assert.True(PhotoCamera.FarTogether < PhotoCamera.FarAlone && PhotoCamera.Moods.Select(m => m.Name).Distinct().Count() == PhotoCamera.Moods.Length, "Stimmungen");
    }
}
