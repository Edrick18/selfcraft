using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Alle Fenster rund um das Inventar (Schritt „UiInventar“) in zwei Bildgrößen: jede Station leer, in Arbeit und voll, das Lager, der Steuerkasten, der
/// Rüstungsständer, Amboss und Werkstück. Was der Server dazu meldet, wird hier vorgegeben, damit jeder Zustand gleich ins Bild kommt. Geprüft wird, ob
/// etwas aus dem Fenster ragt oder abgeschnitten ist; dazu Ziehen und Verteilen mit der Maus und die Zeiten beim Öffnen, Blättern und Überfahren.
/// </summary>
public partial class Probe
{
    /// <summary>Setzt am Klienten, was sonst nur eine Nachricht des Servers setzt.</summary>
    private static void Pretend(GameClient client, string property, object? value) => typeof(GameClient).GetProperty(property)!.SetValue(client, value);

    private static T Hidden<T>(GameClient client, string field) => (T)typeof(GameClient).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(client)!;

    private async Task UiInventar(GameSession s)
    {
        var client = s.Client;
        var server = s.Server!;
        client.SendChat("/zeit 11");
        client.SendChat("/wetter klar");
        s.Player.Body.Pitch = -0.05;
        await FillPack(s);
        var at = new BlockPos((int)Math.Floor(s.Player.WorldPosition.X), (int)Math.Floor(s.Player.WorldPosition.Y) + 12, (int)Math.Floor(s.Player.WorldPosition.Z));
        BlockPos Place(int n) => at.Offset(n * 2, 0, 0);
        var stoves = Stoves.Kinds.Select((k, i) => (Kind: k, Pos: Place(i))).ToArray();
        BlockPos box = Place(7), boxOn = Place(8), board = Place(9), radio = Place(10), stand = Place(11), plain = Place(12);
        server.SetBlocks([.. stoves.Select(x => (x.Pos, Stoves.Make(x.Kind, false))),
            (box, Controls.Box(ControlCondition.Light, false, false, 0)), (boxOn, Controls.Box(ControlCondition.Stock, true, true, 0)), (board, BlockIds.Terminal3), (stand, BlockIds.ArmorStand)]);
        await Until(() => client.World.GetBlock(stand) == BlockIds.ArmorStand, 5, "Blöcke für die Fenster stehen");

        var window = GetWindow();
        var whole = window.Size;
        s.Hud.Visible = false;
        bool first = true;
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await Seconds(0.6);
            string end = $"_{size.X}";
            if (Wanted("h")) await Page("figur" + end, 0.55f, FigureLooks);
            if (Wanted("a")) await InventoryPages(s, end, first);
            if (Wanted("b")) await StationPages(s, end, plain, stoves);
            if (Wanted("c")) await StoragePages(s, end, plain, board);
            if (Wanted("d")) await ControlPages(s, end, box, boxOn);
            if (Wanted("e")) await StandPages(s, end, stand);
            if (Wanted("f")) await WorkPages(s, end, plain);
            first = false;
        }
        if (Wanted("g")) await DragSlots(s);
        window.Size = whole;
        s.Hud.Visible = true;
        await Seconds(0.3);
    }

    /// <summary>Teile des Schritts einzeln: Umgebungsvariable SELFCRAFT_INVENTAR, etwa „ab“; ohne sie alle.</summary>
    private static bool Wanted(string part) => System.Environment.GetEnvironmentVariable("SELFCRAFT_INVENTAR") is not { Length: > 0 } only || only.Contains(part);

    private static ItemStack Some(string name, int count = 1, int data = 0) => ItemNamed(name) is not 0 and var id ? new ItemStack(id, count, data) : throw new Exception($"kein Gegenstand „{name}“");

    private async Task FillPack(GameSession s)
    {
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < StylePack.Length; i++)
        {
            var (name, count) = StylePack[i];
            if (ItemNamed(name) is 0 and var _) continue;
            var stack = Some(name, count);
            if (ItemRegistry.Get(stack.Id).Durability is > 0 and var durability) stack = stack with { Data = durability * (i % 3 == 0 ? 2 : i % 3 == 1 ? 6 : 9) / 10 };
            // die Vorlage beginnt mit den Taschen, ihre letzte Reihe ist die Schnellleiste
            server.SetSlotForTest("Probe", i < 27 ? i + Inventory.FirstContent : i - 27, stack);
        }
        int slot = 0;
        foreach (ushort worn in new[] { ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots })
            server.SetArmorForTest("Probe", ArmorRules.ClothingFirst + slot++, worn);
        await Until(() => s.Client.Inventory.Snapshot().Count(x => !x.IsEmpty) > 25, 5, "Rucksack gefüllt");
        await Seconds(0.5);
    }

    // ---------------- Bild und Prüfung ----------------

    /// <summary>Öffnet das Fenster mit diesem Inhalt, prüft es und fotografiert es.</summary>
    private async Task Station(GameSession s, string name, ContainerMsg? c, TerminalMsg? t = null, Action? then = null, Vector2? mouse = null)
    {
        Pretend(s.Client, nameof(GameClient.Container), c);
        Pretend(s.Client, nameof(GameClient.Terminal), t);
        var watch = Stopwatch.StartNew();
        var before = PaintedBox.Work;
        if (!s.InventoryScreen.IsOpen) s.SetInventoryOpen(true);
        else s.InventoryScreen.Refresh();
        then?.Invoke();
        await Frame();
        await Frame();
        double ms = watch.Elapsed.TotalMilliseconds;
        s.InventoryScreen.ProbeMouse = mouse ?? new Vector2(4, 4);
        await Seconds(0.12);
        var after = PaintedBox.Work;
        var (rect, scale) = s.InventoryScreen.FrameForProbe;
        Note($"  {name}: {ms:0} ms, {after.Painted - before.Painted} Flächen in {after.Milliseconds - before.Milliseconds:0.0} ms, Maßstab {scale:0.00}, Rahmen {rect.Position.X:0} {rect.Position.Y:0} {rect.Size.X:0} {rect.Size.Y:0}");
        CheckWindow(name, s.InventoryScreen);
        if (rect.End.X > s.InventoryScreen.ListLeftForProbe - 4 || rect.Position.X < 4 || rect.Position.Y < 4) Fail($"{name}: das Fenster liegt an der Liste oder am Bildrand ({rect})");
        Shot(name);
    }

    /// <summary>Nichts darf aus dem Bild oder aus seinem Kasten ragen, kein Text darf gekürzt sein.</summary>
    private void CheckWindow(string name, Node screen)
    {
        var view = GetViewport().GetVisibleRect().Grow(1);
        foreach (var c in Below(screen).OfType<Control>().Where(c => c.IsVisibleInTree() && c.Size.X > 0 && c.Size.Y > 0))
        {
            // ohne eigenes Bild: Schleier, leere Bilder und Texte; der Behälter fürs Fenster rechnet mit dessen unverkleinerter Größe, was darin zu sehen ist, wird geprüft
            if (c is ColorRect or CenterContainer or TextureRect { Texture: null } or Label { Text: "" }) continue;
            bool scrolled = Above(c).Any(p => p is ScrollContainer);
            var rect = c.GetGlobalRect();
            if (!scrolled && !view.Encloses(rect)) Fail($"{name}: {Describe(c)} ragt aus dem Bild ({rect})");
            if (c is Label { Text.Length: > 0 } l)
            {
                bool trims = l.TextOverrunBehavior != TextServer.OverrunBehavior.NoTrimming || l.ClipText;
                var font = l.GetThemeFont("font");
                float wide = l.Text.Split('\n').Max(line => font.GetStringSize(line, HorizontalAlignment.Left, -1, l.GetThemeFontSize("font_size")).X);
                if (trims && wide > l.Size.X + 1) Note($"  gekürzt in {name}: „{l.Text}“ braucht {wide:0}, hat {l.Size.X:0}");
                else if (!trims && l.AutowrapMode == TextServer.AutowrapMode.Off && wide > l.Size.X + 2) Fail($"{name}: „{l.Text}“ braucht {wide:0}, hat {l.Size.X:0}");
            }
            if (c.GetParent() is Container box and not ScrollContainer && !scrolled && !box.GetGlobalRect().Grow(1.5f).Encloses(rect)) Fail($"{name}: {Describe(c)} ragt aus {box.GetType().Name} ({rect} in {box.GetGlobalRect()})");
        }

        static IEnumerable<Node> Below(Node n) => n.GetChildren().SelectMany(k => Below(k).Prepend(k));
        static IEnumerable<Node> Above(Node n)
        {
            for (var p = n.GetParent(); p is not null; p = p.GetParent()) yield return p;
        }
        static string Describe(Control c) => c switch { Label l => $"„{l.Text}“", Button b => $"Knopf „{b.Text}“", _ => c.GetType().Name };
    }

    // ---------------- Figur ----------------

    /// <summary>Helle und dunkle Haut, Haare und Rüstung vor dem Leinen, in der Größe des Inventars und des Charakterfensters; dazu die Nährstoffbalken.</summary>
    private static void FigureLooks(Control root)
    {
        // je Reihe der Auswahl vier Bit: Statur, Haut, Frisur, Haarfarbe
        static Appearance Look(int skin, int hair, int color) => new((ulong)(skin << 4 | hair << 8 | color << 12));
        static FigureView Figure(Appearance look, Vector2 size, params ushort[] worn)
        {
            var view = new FigureView(look) { CustomMinimumSize = size, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            var slots = new ushort[ArmorRules.Slots];
            foreach (var (id, i) in worn.Select((id, i) => (id, i))) slots[ArmorRules.ClothingFirst + i] = id;
            view.Wear(slots);
            return view;
        }
        static ItemStack Part(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) => new(ArmorParts.Id(spot, form, stuff), 1);
        var small = new Vector2(150, 300);
        var dark = Figure(Look(0, 0, 2), small);
        dark.Wear([], [Part(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Iron), Part(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Iron), Part(ArmorSpot.UpperArms, ArmorForm.Leather, ArmorStuff.Leather), Part(ArmorSpot.Thighs, ArmorForm.Chain, ArmorStuff.Iron), Part(ArmorSpot.Shins, ArmorForm.Plate, ArmorStuff.Steel)]);
        var many = new GridContainer { Columns = 4, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        foreach (var f in new[]
        {
            Figure(Look(7, 3, 2), small), Figure(Look(2, 3, 9), small), Figure(Look(5, 4, 8), small), Figure(Look(6, 0, 0), small),
            Figure(Look(0, 5, 5), small), Figure(Look(4, 7, 6), small), Figure(Look(0, 0, 3), small, ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots), dark,
        }) many.AddChild(f);
        var stage = Styled(new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }, "panel", UiTheme.Pit(4)); // wie im Charakterfenster
        stage.AddChild(Figure(Look(0, 3, 2), new Vector2(360, 560)));
        var row = Box(false, 20, many, stage);
        row.Alignment = BoxContainer.AlignmentMode.Center;
        Fill(root, row);

        // die Nährstoffbalken der Anzeige: knapp, mittel und über dem natürlichen Stand
        var bars = Box(true, 6);
        foreach (var (color, value, natural) in new[] { (new Color(0.45f, 0.82f, 0.35f), 12f, 60f), (new Color(0.96f, 0.62f, 0.26f), 55f, 50f), (new Color(0.68f, 0.52f, 0.98f), 150f, 120f) })
        {
            var bar = new NutrientBar(color);
            bar.Set(value, natural);
            bars.AddChild(bar);
        }
        var board = Styled(new PanelContainer { Position = new Vector2(12, 12) }, "panel", UiTheme.Frame(20));
        board.AddChild(bars);
        root.AddChild(board);
    }

    // ---------------- Inventar und Rezepte ----------------

    private async Task InventoryPages(GameSession s, string end, bool first)
    {
        var screen = s.InventoryScreen;
        if (first)
        {
            var before = PaintedBox.Work;
            for (int k = 1; k <= 4; k++)
            {
                var watch = Stopwatch.StartNew();
                s.SetInventoryOpen(true);
                double call = watch.Elapsed.TotalMilliseconds;
                await Frame();
                await Frame();
                Note($"  Inventar zum {k}. Mal öffnen: {call:0.0} ms im Aufruf, {watch.Elapsed.TotalMilliseconds:0.0} ms bis zum zweiten Bild");
                await Seconds(0.15);
                s.SetInventoryOpen(false);
                await Frame();
            }
            var after = PaintedBox.Work;
            Note($"  dabei gemalt: {after.Painted - before.Painted} Flächen in {after.Milliseconds - before.Milliseconds:0.0} ms, im Speicher {after.Count} Bilder, {after.Bytes / 1048576.0:0.0} MB");
        }
        await Station(s, "inv_01_offen" + end, null);
        await Station(s, "inv_02_kurztext" + end, null, mouse: screen.SlotCenterForProbe(ItemNamed("Kupferspitzhacke")));
        await Station(s, "inv_03_rezept" + end, null, then: () => screen.ShowRecipeOf(ItemNamed("Eisenspitzhacke")));
        await Station(s, "inv_04_rezept_hier" + end, null, then: () => screen.ShowRecipeOf(BlockIds.Chest));
        await Station(s, "inv_05_verwendung" + end, null, then: () => screen.ShowRecipeOf(ItemNamed("Holzkohle"), true));
        await Station(s, "inv_06_treppen" + end, null, then: () => screen.ShowRecipeOf(ItemCatalog.Listed.First(d => ItemCatalog.Family(d.Id).Count() > 6).Id));
        await Station(s, "inv_07_suche_leer" + end, null, then: () => screen.SetSearch("zzz"));
        screen.SetSearch("");
        await HoverTimes(s, end);
        s.SetInventoryOpen(false);
        await Frame();
    }

    /// <summary>Bildzeiten, während die Maus über alle Felder und die Liste fährt und die Liste blättert.</summary>
    private async Task HoverTimes(GameSession s, string end)
    {
        var screen = s.InventoryScreen;
        var view = GetViewport().GetVisibleRect().Size;
        async Task<string> Times(int frames, Action<int> each)
        {
            var times = new List<double>();
            for (int k = 0; k < frames; k++)
            {
                long start = Stopwatch.GetTimestamp();
                each(k);
                await Frame();
                times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }
            times.Sort();
            return $"Mittel {times.Average():0.0} ms, 99 % unter {times[(int)(times.Count * 0.99)]:0.0} ms, längstes {times[^1]:0.0} ms";
        }
        async Task Sweep(string what, Vector2 from, Vector2 to)
        {
            var before = PaintedBox.Work;
            string times = await Times(150, k =>
            {
                float t = k / 149f;
                var at = new Vector2(Mathf.Lerp(from.X, to.X, t * 5 % 1), Mathf.Lerp(from.Y, to.Y, t));
                MapMouse(at);
                screen.ProbeMouse = at;
            });
            var after = PaintedBox.Work;
            Note($"  {what}{end}: {times}; {after.Painted - before.Painted} Flächen in {after.Milliseconds - before.Milliseconds:0.0} ms gemalt");
        }
        Note($"  Ruhe{end}: {await Times(100, _ => { })}");
        var rect = screen.FrameForProbe.Rect;
        await Sweep("Maus über den Rucksack", rect.Position + rect.Size * new Vector2(0.05f, 0.5f), rect.Position + rect.Size * new Vector2(0.6f, 0.95f));
        await Sweep("Maus über die Liste", new Vector2(view.X - 350, 60), new Vector2(view.X - 20, view.Y - 70));
        Note($"  Liste blättern{end}: {await Times(80, k => screen.PageForProbe(k % 2 == 0 ? 1 : -1))}");
        screen.ProbeMouse = new Vector2(4, 4);
        MapMouse(new Vector2(4, 4));
    }

    // ---------------- Öfen, Maschinen, Herde ----------------

    private static ItemStack[] Laid(ContainerKind kind, params (int Slot, ItemStack Stack)[] put)
    {
        var slots = Enumerable.Repeat(ItemStack.Empty, ContainerRules.SlotCount(kind)).ToArray();
        foreach (var (slot, stack) in put) slots[slot] = stack;
        return slots;
    }

    private async Task StationPages(GameSession s, string end, BlockPos plain, (StoveKind Kind, BlockPos Pos)[] stoves)
    {
        s.InventoryScreen.ShowRecipeOf(0);
        ItemStack charcoal = Some("Holzkohle", 14), firewood = new(ItemIds.Firewood, 5), ore = Some("Kupferkies", 9), iron = Some("Eisenbarren", 3), ironOre = new(ItemIds.IronOreChunk, 12);
        ItemStack copper = new(ItemIds.CopperNugget, 16), tin = new(ItemIds.Cassiterite, 2), carrot = new(ItemIds.Carrot, 4), pot = new(ItemIds.CookingPot, 1), crucible = new(ItemIds.Crucible, 1);
        Task At(string name, ContainerKind kind, ItemStack[] slots, bool lit = false, float burn = 0, float progress = 0, string info = "", ContainerGauges g = default, int setting = 0, BlockPos? pos = null, int setting2 = 0) =>
            Station(s, name + end, new ContainerMsg(kind, pos ?? plain, slots, lit, burn, progress, "", info, setting, setting2, g));

        await At("ofen_01_feuerstelle_leer", ContainerKind.Campfire, Laid(ContainerKind.Campfire), g: new(HeatState.Out, 20));
        await At("ofen_02_feuerstelle_topf", ContainerKind.Campfire, Laid(ContainerKind.Campfire, (0, firewood), (1, pot), (4, carrot), (5, new(ItemIds.RawMeat, 2)), (6, new(ItemIds.Turnip, 1))), true, 0.7f, 0.45f, "Im Kochtopf: 2 Portionen Eintopf", new(HeatState.Burning, 412, 700));
        await At("ofen_03_feuerstelle_tiegel", ContainerKind.Campfire, Laid(ContainerKind.Campfire, (0, firewood), (1, crucible), (4, copper), (5, tin)), true, 0.35f, 0, "Im Tiegel: 90 Einheiten Bronze, 612 °C, schmilzt bei 950 °C, geschmolzen 30 % · Dieses Feuer wird dafür nicht heiß genug", new(HeatState.Burning, 612, 700, Melted: 0.3f));
        await At("ofen_04_feuerstelle_glut", ContainerKind.Campfire, Laid(ContainerKind.Campfire, (1, new(ItemIds.RawMeat, 6)), (2, new(ItemIds.CookedMeat, 3))), false, 0, 0.8f, "", new(HeatState.Embers, 160));
        await At("ofen_05_schmelzofen", ContainerKind.Smelter, Laid(ContainerKind.Smelter, (0, charcoal), (1, ore), (2, tin), (5, Some("Gussform (Barren)")), (6, Some("Bronzebarren"))), true, 0.8f, 0.6f, "Schmelze: 14 Kupfer – zu wenig Zinn für Bronze · Blasebalg: doppelt so schnell", new(MeltCopper: 14, MeltTin: 2, MeltCapacity: 24, MeltCost: 20));
        await At("ofen_06_rennofen", ContainerKind.Bloomery, Laid(ContainerKind.Bloomery, (0, charcoal), (1, ironOre)), true, 1, 0.42f, "Brennt: 2 Luppen, noch 5,8 Spielstunden.", new(HeatState.Burning, 1180, 1300));
        await At("ofen_07_rennofen_ohne", ContainerKind.Bloomery, Laid(ContainerKind.Bloomery), info: "Kein Kamin auf dem Ofen.", g: new(HeatState.Out, 20, Incomplete: true));
        await At("ofen_08_esse", ContainerKind.Forge, Laid(ContainerKind.Forge, (0, charcoal), (8, Heat.With(iron with { Count = 1 }, 860)), (3, crucible), (4, copper)), true, 0.55f, 0, "Im Tiegel: 80 Einheiten Kupfer, 860 °C, schmilzt bei 1084 °C · Erhitzen: Eisenbarren 860 °C, schmiedbar", new(HeatState.Burning, 860, 1300));
        await At("ofen_09_zementation", ContainerKind.Cementation, Laid(ContainerKind.Cementation, (0, charcoal), (1, charcoal), (2, iron), (3, iron), (4, iron)), true, 0.9f, 0.63f, "9 Eisen wird zu Blasenstahl: 63 %, noch etwa 27 Spielstunden bei voller Glut.", new(HeatState.Burning, 1040, 1100));
        await At("ofen_10_koksofen", ContainerKind.CokeOven, Laid(ContainerKind.CokeOven, (0, Some("Steinkohle", 48)), (1, Some("Koks", 12))), true, 0, 0.27f, "24 Steinkohle verkoken: 27 %, noch etwa 9 Spielstunden bei voller Glut. · Danach brennen 24 Steinkohle weiter.", new(HeatState.Burning, 910, 1000));
        await At("ofen_11_hochofen", ContainerKind.BlastFurnace, Laid(ContainerKind.BlastFurnace, (0, Some("Koks", 20)), (1, ironOre), (3, Some("Kalkstein", 8)), (2, new(ItemIds.PigIron, 4)), (4, new(ItemIds.Slag, 7))), true, 0.66f, 0.5f, "Gebläse: Kraft: 40 von 40", new(HeatState.Burning, 1540, 1700), setting2: 6);
        await At("ofen_12_frischherd", ContainerKind.Finery, Laid(ContainerKind.Finery, (0, charcoal), (1, new(ItemIds.PigIron, 6)), (2, iron)), true, 0.5f, 0.3f, "Gebläse: Kraft: 25 von 20\nZiel Stahl: je Roheisen 40 s bei voller Kraft.", new(HeatState.Burning, 1250, 1300), 1);
        await At("ofen_13_backofen", ContainerKind.Oven, Laid(ContainerKind.Oven, (0, firewood), (1, new(ItemIds.Dough, 1, 0, Baking.Done / 100 * 64)), (2, new(ItemIds.Dough, 1, 0, Baking.Done / 100 * 21)), (3, new(ItemIds.Loaf, 1))), false, 0, 0.5f, "noch 1,4 Spielstunden zum Backen · Backt: 64 %, 21 %", new(HeatState.Afterheat, 236));
        await At("ofen_14_dampfmaschine", ContainerKind.SteamEngine, Laid(ContainerKind.SteamEngine, (0, Some("Steinkohle", 30))), true, 0.8f, 0, "Gibt 80 Kraft · Wasser: 2,0 l/s über Rohre · Kraft: 60 von 80", new(HeatState.Burning, 600, 1000));
        await At("ofen_15_dampfmaschine_aus", ContainerKind.SteamEngine, Laid(ContainerKind.SteamEngine), info: "Wasser fehlt", g: new(HeatState.Out, 20));
        await At("ofen_16_brenngrube", ContainerKind.PitKiln, Laid(ContainerKind.PitKiln), true, 0.5f, 0.35f);

        await At("masch_01_muehle", ContainerKind.Mill, Laid(ContainerKind.Mill, (0, new(ItemIds.Wheat, 20)), (1, new(ItemIds.Flour, 7))), progress: 0.55f, info: "Kraft: 12 von 10");
        await At("masch_02_saegewerk", ContainerKind.Sawmill, Laid(ContainerKind.Sawmill), info: "Kraft fehlt");
        await At("masch_03_pochwerk", ContainerKind.StampMill, Laid(ContainerKind.StampMill), info: "Kraft: 0 von 10");
        await At("masch_04_drahtzieherei", ContainerKind.WireDrawer, Laid(ContainerKind.WireDrawer, (0, Some("Kupferbarren", 5))), progress: 0.2f, info: "Kraft: 30 von 20");
        await At("masch_05_hammerwerk", ContainerKind.TripHammer, Laid(ContainerKind.TripHammer), progress: 0.4f, info: "Kein Stück auf dem Amboss\nKraft: 20 von 20\nGebrachte Barren werden: Eisenplatte");
        await At("masch_06_elektroofen", ContainerKind.ElectricFurnace, Laid(ContainerKind.ElectricFurnace, (0, Some("Quarz", 6)), (2, Some("Koks", 6))), progress: 0.72f, info: "Strom: 400 von 400 W");
        await At("masch_07_loetautomat", ContainerKind.SolderRobot, Laid(ContainerKind.SolderRobot), info: "Kein Strom");

        foreach (var (kind, pos) in stoves)
        {
            bool fire = !kind.Steam && !kind.Electric;
            int n = kind.Index;
            var slots = Laid(ContainerKind.Stove, (Stoves.PotInputA, pot), (Stoves.ContentFirstA, carrot), (Stoves.ContentFirstA + 1, new(ItemIds.RawMeat, 2)));
            if (fire) slots[Stoves.FuelSlot] = firewood;
            if (kind.Pots > 1) (slots[Stoves.PotInputB], slots[Stoves.PotOutputB]) = (new(ItemIds.RawMeat, 4), new(ItemIds.CookedMeat, 2));
            await At($"herd_{n + 1}_{kind.Key}_an", ContainerKind.Stove, slots, true, 0.6f, 0.4f, fire ? "Das Feuer brennt · Kochtopf: 2 Portionen Eintopf" : kind.Steam ? "unter Dampf · Topf A: 2 Portionen Eintopf" : "heizt mit 1200 W · Topf A: 2 Portionen Eintopf", new(HeatState.Burning, 150, fire ? 700 : 150, Progress2: 0.85f), pos: pos);
            if (n is 1 or 4 or 5) await At($"herd_{n + 1}_{kind.Key}_aus", ContainerKind.Stove, Laid(ContainerKind.Stove), info: kind.Steam ? "kein Dampf" : kind.Electric ? "kein Strom" : "", g: new(HeatState.Out, 20, Incomplete: kind.Electric), pos: pos);
        }
        await At("herd_7_glut", ContainerKind.Stove, Laid(ContainerKind.Stove, (Stoves.PotOutputA, new(ItemIds.CookedMeat, 2))), g: new(HeatState.Embers, 90), pos: stoves[2].Pos);
    }

    // ---------------- Truhen, Strom, Lager ----------------

    private async Task StoragePages(GameSession s, string end, BlockPos plain, BlockPos board)
    {
        s.InventoryScreen.ShowRecipeOf(0);
        var listed = ItemCatalog.Listed.ToList();
        ItemStack[] Full(ContainerKind kind, int many) => [.. Enumerable.Range(0, ContainerRules.SlotCount(kind)).Select(i => i < many ? new ItemStack(listed[i * 37 % listed.Count].Id, 1 + i * 7 % 60) : ItemStack.Empty)];
        Task At(string name, ContainerKind kind, ItemStack[] slots, string info = "", int setting = 0, int setting2 = 0, float progress = 0, bool lit = false, float burn = 0, string label = "") =>
            Station(s, name + end, new ContainerMsg(kind, plain, slots, lit, burn, progress, label, info, setting, setting2));

        await At("truhe_01_voll", ContainerKind.Chest, Full(ContainerKind.Chest, 27), "Regel: Rohstoffe", (int)ItemCategory.Raw);
        await At("truhe_02_leer", ContainerKind.Chest, Full(ContainerKind.Chest, 0), "Regel: Alles");
        await At("truhe_03_eingabe", ContainerKind.InputChest, Full(ContainerKind.InputChest, 9), "Regel: nur Kupferspitzhacke", (int)ItemCategory.Single, ItemNamed("Kupferspitzhacke"));
        await At("truhe_04_ausgabe", ContainerKind.OutputChest, Full(ContainerKind.OutputChest, 4), "Hält 128 × Eichenbretter vorrätig", ItemNamed("Eichenbretter"), 128);
        await At("truhe_05_lagerzugang", ContainerKind.StoragePort, Full(ContainerKind.StoragePort, 1), "Gibt Eisenbarren aus, 64 bleiben im Lager");
        await At("truhe_06_melder", ContainerKind.StorageAlarm, Full(ContainerKind.StorageAlarm, 0), "Meldet, wenn weniger als 64 Holzkohle im Lager liegen");
        await At("truhe_07_kuehlschrank", ContainerKind.Fridge, Full(ContainerKind.Fridge, 12), "Strom: 60 von 60 W");
        await At("truhe_08_fass", ContainerKind.Barrel, Full(ContainerKind.Barrel, 0));
        await At("truhe_09_trichter", ContainerKind.Hopper, Full(ContainerKind.Hopper, 3));
        await At("truhe_10_wagen", ContainerKind.Cart, Full(ContainerKind.Cart, 7));
        await At("truhe_11_nest", ContainerKind.Henbox, Laid(ContainerKind.Henbox, (0, new(ItemIds.Egg, 3))));
        await At("truhe_12_trog", ContainerKind.Trough, Laid(ContainerKind.Trough, (0, new(ItemIds.Wheat, 12))));
        await At("truhe_13_klimageraet", ContainerKind.Climate, Full(ContainerKind.Climate, 0), "Kühlt mit 180 W, im Raum 9 °C", -4);
        await At("truhe_14_akku", ContainerKind.Battery, Full(ContainerKind.Battery, 0), "Lädt mit 120 W", progress: 0.72f);
        await At("truhe_15_ladestation", ContainerKind.Charger, Full(ContainerKind.Charger, 0), "Kein Strom", progress: 0.1f);
        await At("truhe_16_solarzelle", ContainerKind.SolarPanel, Full(ContainerKind.SolarPanel, 0), "Gibt 42 W", progress: 0.42f);
        await At("truhe_17_portal", ContainerKind.Gantry, Full(ContainerKind.Gantry, 16), "Fährt · Strom: 120 von 120 W");
        await At("truhe_18_laufwerk", ContainerKind.CellDrive, Laid(ContainerKind.CellDrive, (0, new(ItemIds.StorageCell, 1)), (1, new(ItemIds.StorageCell, 1))), "2 Zellen · 24 W");
        await At("truhe_19_amboss", ContainerKind.Anvil, Full(ContainerKind.Anvil, 0), progress: 0.5f);
        var displays = Hidden<Dictionary<BlockPos, ItemStack[]>>(s.Client, "_displays");
        displays[plain] = Laid(ContainerKind.Crafter, (Cells.CrafterToolSlot, new(BlockIds.Chest, 1)));
        await At("truhe_20_fertiger", ContainerKind.Crafter, Laid(ContainerKind.Crafter, (0, Some("Eichenbretter", 1)), (1, Some("Eichenbretter", 1)), (4, Some("Eisenbarren", 1)), (Cells.CrafterToolSlot, Some("Eisenspitzhacke"))), "Stellt her: Truhe", progress: 0.6f);
        displays.Remove(plain);

        var entries = listed.Where((_, i) => i % 5 == 0).Take(110).Select((d, i) => new TerminalEntry(d.Id, d.Durability is > 0 and var n ? n * (i % 10) / 10 : 0, i % 7 == 0 ? 12_400 : i % 4 == 0 ? 3 : 64 * (i % 9) + 1, i)).ToArray();
        Pretend(s.Client, nameof(GameClient.Crafting), CraftStateMsg.None);
        await Station(s, "lager_01_brett" + end, null, new TerminalMsg(plain, 1, [.. entries.Take(17)], [], 3));
        await Station(s, "lager_02_buch" + end, null, new TerminalMsg(board, 3, entries, [entries[3].ItemId, entries[8].ItemId], 24));
        await Station(s, "lager_03_rezept" + end, null, new TerminalMsg(board, 3, entries, [entries[3].ItemId], 24), () => s.InventoryScreen.ShowRecipeOf(BlockIds.Chest));
        s.InventoryScreen.ShowRecipeOf(0);
        ushort[] made = [BlockIds.Chest, ItemNamed("Fackel"), ItemNamed("Eisenspitzhacke"), ItemNamed("Eichenbretter"), ItemNamed("Fass"), ItemNamed("Kerze")];
        Pretend(s.Client, nameof(GameClient.Crafting), new CraftStateMsg(3, 2,
        [
            new(1, made[2], 4, 1, false, ""), new(2, made[1], 256, 120, true, ""), new(3, ItemNamed("Pfeil mit Steinspitze"), 99_999, 12, true, "Es fehlen 24 × Feder und 12 × Steinspitze für Pfeile"),
            new(4, made[4], 1, 0, false, "Kein Strom"), new(5, BlockIds.Terminal3, 2, 0, false, "wartet"),
        ], made[2], 17));
        s.InventoryScreen.ShowCraftable(true); // fragt den Server, seine leere Antwort muss vorher da sein
        await Seconds(0.4);
        Pretend(s.Client, nameof(GameClient.Craftable), made);
        await Station(s, "lager_04_herstellbar" + end, null, new TerminalMsg(board, 4, entries, [], 24), () => s.InventoryScreen.SelectCraft(made[2]));
        s.InventoryScreen.ShowCraftable(false);
        Pretend(s.Client, nameof(GameClient.Crafting), CraftStateMsg.None);
        Pretend(s.Client, nameof(GameClient.Terminal), null);
        s.SetInventoryOpen(false);
        await Frame();
    }

    // ---------------- Steuerkasten, Rüstungsständer, Amboss ----------------

    private async Task ControlPages(GameSession s, string end, BlockPos box, BlockPos boxOn)
    {
        async Task At(string name, ControlRule rule, string reading, int gap = 0, bool on = false)
        {
            if (on)
            {
                ushort lit = Controls.Box(rule.Condition, true, true, 0); // der Server misst bald nach und schaltet wieder aus
                bool seen = false;
                for (int tries = 0; !seen && tries < 8; tries++) // misst er im selben Takt, kommt das Leuchten beim Client nie an
                {
                    s.Server!.SetBlocks((boxOn, BlockIds.Air));
                    await Until(() => s.Client.World.GetBlock(boxOn) == BlockIds.Air, 3, "alter Steuerkasten weg");
                    s.Server!.SetBlocks((boxOn, lit));
                    ulong since = Time.GetTicksMsec();
                    while (!(seen = s.Client.World.GetBlock(boxOn) == lit) && Time.GetTicksMsec() - since < 400) await Frame();
                }
                if (!seen) Fail("Lampe am Steuerkasten geht nicht an");
            }
            await Station(s, name + end, new ContainerMsg(ContainerKind.ControlBox, on ? boxOn : box, [], false, 0, 0, "", reading, rule.Setting, rule.Setting2), then: () => s.InventoryScreen.OpenControlGap(gap));
        }
        await At("steuer_01_licht", new(ControlCondition.Light), "Es ist hell (Licht 14)");
        await At("steuer_02_bedingung", new(ControlCondition.Moisture, true), "Der Boden ist zu 63 % feucht", 1);
        await At("steuer_03_an_aus", new(ControlCondition.Temperature, false, true, 0, -12), "Es sind 8 °C", 2);
        await At("steuer_04_vorrat", new(ControlCondition.Stock, true, false, ItemNamed("Pfeil mit Steinspitze"), 1280), "1412 im Lager", on: true);
        await At("steuer_05_gegenstand", new(ControlCondition.Stock), "Kein Gegenstand gewählt", 3, on: true);
        await At("steuer_06_uhr", new(ControlCondition.Clock, false, false, 0, 37, 12), "Es ist 11:20");
    }

    private async Task StandPages(GameSession s, string end, BlockPos stand)
    {
        var slots = Laid(ContainerKind.ArmorStand);
        void Put(ArmorSpot spot, ArmorForm form, ArmorStuff stuff, int wear)
        {
            ushort id = ArmorParts.Id(spot, form, stuff);
            slots[ArmorParts.Slot(spot, ArmorParts.LayerOf(form))] = new ItemStack(id, 1, ArmorParts.Info(id)!.Durability * wear / 100);
        }
        foreach (var spot in new[] { ArmorSpot.Helm, ArmorSpot.Chest, ArmorSpot.UpperArms, ArmorSpot.Thighs })
        {
            Put(spot, ArmorForm.Padding, ArmorStuff.Linen, 20);
            if (spot != ArmorSpot.Thighs) Put(spot, ArmorForm.Chain, ArmorStuff.Iron, 50);
        }
        Put(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Steel, 0);
        Put(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Bronze, 85);
        Put(ArmorSpot.Visor, ArmorForm.Visor, ArmorStuff.Steel, 40);
        await Station(s, "staender_01_teile" + end, new ContainerMsg(ContainerKind.ArmorStand, stand, slots, false, 0, 0));
        var held = new ItemStack(ArmorParts.Id(ArmorSpot.UpperArms, ArmorForm.Plate, ArmorStuff.Iron), 1);
        Pretend(s.Client, nameof(GameClient.Cursor), held);
        await Station(s, "staender_02_passt" + end, new ContainerMsg(ContainerKind.ArmorStand, stand, slots, false, 0, 0), mouse: s.InventoryScreen.FrameForProbe.Rect.GetCenter());
        Pretend(s.Client, nameof(GameClient.Cursor), new ItemStack(ArmorParts.Id(ArmorSpot.Thighs, ArmorForm.Plate, ArmorStuff.Iron), 1));
        await Station(s, "staender_03_gesperrt" + end, new ContainerMsg(ContainerKind.ArmorStand, stand, slots, false, 0, 0), mouse: s.InventoryScreen.FrameForProbe.Rect.GetCenter());
        Pretend(s.Client, nameof(GameClient.Cursor), ItemStack.Empty);
        Pretend(s.Client, nameof(GameClient.Container), null);
        s.SetInventoryOpen(false);
        await Frame();
    }

    private async Task WorkPages(GameSession s, string end, BlockPos plain)
    {
        foreach (var (name, item, heat) in new[] { ("eisen", Some("Eisenbarren"), 900), ("kupfer_kalt", Some("Kupferbarren"), 200), ("luppe", new ItemStack(ItemIds.Bloom, 1), 1000) })
        {
            Pretend(s.Client, nameof(GameClient.Smith), new SmithView(plain, Heat.With(item, heat)));
            var watch = Stopwatch.StartNew();
            s.AnvilPicker.Open();
            await Frame();
            await Frame();
            Note($"  Amboss {name}: {watch.Elapsed.TotalMilliseconds:0} ms");
            await Seconds(0.15);
            CheckWindow("amboss_" + name + end, s.AnvilPicker);
            Shot("amboss_" + name + end);
            s.AnvilPicker.Close();
        }
        Pretend(s.Client, nameof(GameClient.Smith), null);
        s.SmithModeMenu.Open(SmithMode.Upset);
        await Seconds(0.15);
        CheckWindow("hammer" + end, s.SmithModeMenu);
        Shot("hammer" + end);
        s.SmithModeMenu.Close();

        var pieces = Hidden<Dictionary<BlockPos, Workpiece>>(s.Client, "_workpieces");
        foreach (var kind in new[] { WorkKind.Knapping, WorkKind.Clay })
        {
            pieces[plain] = new Workpiece { Kind = kind };
            s.WorkScreen.Open(plain);
            await Seconds(0.2);
            CheckWindow($"werkstueck_{kind}{end}", s.WorkScreen);
            Shot($"werkstueck_{kind}{end}");
            s.WorkScreen.Close();
        }
        pieces.Remove(plain);
    }

    // ---------------- Ziehen und Verteilen ----------------

    /// <summary>Mit der Maus: aufnehmen, über drei Felder ziehen und verteilen, wieder aufnehmen, ablegen; der Server rechnet.</summary>
    private async Task DragSlots(GameSession s)
    {
        var client = s.Client;
        var screen = s.InventoryScreen;
        await FillPack(s);
        s.SetInventoryOpen(true);
        await Seconds(0.4);
        ushort log = ItemNamed("Eichenstamm");
        int from = Enumerable.Range(0, client.Inventory.Size).First(i => client.Inventory[i].Id == log);
        int[] to = [.. Enumerable.Range(9, 27).Where(i => client.Inventory[i].IsEmpty).Take(3)];
        int all = client.Inventory[from].Count;
        void Move(Vector2 at) => MapMouse((screen.ProbeMouse = at).Value);
        void Press(Vector2 at, MouseButton button, bool down)
        {
            Move(at);
            MapMouse(at, button, down);
        }
        Vector2 Mid(int slot) => screen.InventorySlotCenterForProbe(slot);

        Press(Mid(from), MouseButton.Left, true);
        Press(Mid(from), MouseButton.Left, false);
        await Until(() => client.Cursor.Id == log && client.Cursor.Count == all, 3, "Stapel am Mauszeiger");
        Press(Mid(to[0]), MouseButton.Left, true);
        foreach (int slot in to)
        {
            Move(Mid(slot));
            await Seconds(0.15);
        }
        Shot("ziehen_1_ueber_drei_felder");
        Press(Mid(to[^1]), MouseButton.Left, false);
        await Until(() => client.Cursor.IsEmpty && to.All(i => client.Inventory[i].Count == all / 3), 3, "gleichmäßig verteilt");
        Note($"  Ziehen: {all} Stämme auf drei Felder verteilt: {string.Join(", ", to.Select(i => client.Inventory[i].Count))}");
        Press(Mid(to[0]), MouseButton.Right, true); // die Hälfte aufnehmen
        Press(Mid(to[0]), MouseButton.Right, false);
        await Until(() => client.Cursor.Count == all / 3 - all / 3 / 2, 3, "die Hälfte am Mauszeiger");
        Move(Mid(from));
        await Seconds(0.1);
        Shot("ziehen_2_am_mauszeiger");
        Press(Mid(from), MouseButton.Left, true);
        await Frame();
        Press(Mid(from), MouseButton.Left, false);
        await Until(() => client.Cursor.IsEmpty && client.Inventory[from].Id == log, 3, "abgelegt");
        Note("  Aufnehmen, Hälfte nehmen und Ablegen mit der Maus: wie immer");
        s.SetInventoryOpen(false);
        screen.ProbeMouse = null;
    }
}
