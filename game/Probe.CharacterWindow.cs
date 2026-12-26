using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using OutfitRules = Selfcraft.Core.World.Outfit;

namespace Selfcraft.Game;

/// <summary>
/// Das Charakterfenster auf C neben dem Inventar auf E (Schritt „CharacterWindowLook“): jedes für sich und beide, in mehreren Bildgrößen ohne
/// Überlappen, Anziehen durch Ziehen und Umschalt-Klick, die Werte, Truhen ohne Ausrüstung, Verschieben, das „?“. Mit „English“ davor auch die
/// englischen Bilder.
/// </summary>
public partial class Probe
{
    private async Task CharacterWindowLook(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var ui = s.InventoryScreen;
        var feet = await CleanGround(s);
        string lang = Lang.Current == GameLanguage.English ? "_en" : "";
        var window = GetWindow();
        var usual = window.Size;

        static ItemStack I(ushort id, int count = 1) => new(id, count);
        ushort helmet = Metals.Armor(Metal.Iron, ArmorPiece.Helmet), chest = Metals.Armor(Metal.Iron, ArmorPiece.Chest), legs = Metals.Armor(Metal.Iron, ArmorPiece.Legs);
        ushort[] clothes = [ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots];
        server.WearBagForTest("Probe", 0, ItemIds.Backpack, I(ItemIds.Flint, 9), I(ItemIds.DryGrass, 20), I(ItemIds.Bread, 3));
        server.SetSlotForTest("Probe", 0, I(helmet));
        server.SetSlotForTest("Probe", 1, I(chest));
        server.SetSlotForTest("Probe", 2, I(ItemIds.FlintAxe));
        server.SetArmorForTest("Probe", (int)ArmorPiece.Legs, legs);
        for (int i = 0; i < clothes.Length; i++) server.SetArmorForTest("Probe", ArmorRules.ClothingFirst + i, clothes[i]);
        server.SetHeadlampForTest("Probe", I(ItemIds.Headlamp));
        server.SetOffHandForTest("Probe", I(ItemIds.WoodTongs));
        server.SetNutrientsForTest("Probe", 1500, 900, 300, 600, 150);
        server.SetSatietyForTest("Probe", 900);
        await Until(() => client.Inventory[1].Id == chest && client.Armor[(int)ArmorPiece.Legs].Id == legs && client.Armor[OutfitRules.HeadlampSlot].Id == ItemIds.Headlamp
            && client.OffHand.Id == ItemIds.WoodTongs && client.Stats is { } st && st.Nutrients[0] > 1400, 5, "Ausrüstung und Werte da");

        // Die Prüfung: ganz im Bild, keins über dem anderen, keins über der Liste
        void Apart(string what)
        {
            var view = GetViewport().GetVisibleRect();
            var own = ui.CharacterRectForProbe;
            var (frame, scale) = ui.FrameForProbe;
            Note($"  {what}: Charakter {own}, Inventar {(ui.MainOpen ? frame : default)} (Maßstab {scale:0.00}), Liste ab {ui.ListLeftForProbe:0}");
            if (ui.CharacterOpen && !view.Grow(1).Encloses(own)) Fail($"{what}: Charakterfenster ragt aus dem Bild {own}");
            if (ui.MainOpen && !view.Grow(1).Encloses(frame)) Fail($"{what}: Inventar ragt aus dem Bild {frame}");
            if (ui.MainOpen && ui.CharacterOpen && own.Grow(-1).Intersects(frame)) Fail($"{what}: Charakterfenster und Inventar überlappen ({own}, {frame})");
            if (ui.CharacterOpen && own.End.X > ui.ListLeftForProbe + 1) Fail($"{what}: Charakterfenster liegt auf der Gegenstandsliste");
            if (ui.MainOpen && frame.End.X > ui.ListLeftForProbe + 1) Fail($"{what}: Inventar liegt auf der Gegenstandsliste");
        }
        async Task Press(Key key, bool main, bool character, string what)
        {
            await Tap(key);
            await Seconds(0.25);
            if (ui.MainOpen != main || ui.CharacterOpen != character)
                Fail($"{what}: Inventar {(ui.MainOpen ? "offen" : "zu")}, Charakterfenster {(ui.CharacterOpen ? "offen" : "zu")}");
            if (!main && !character && !MouseCapture.Captured) Fail($"{what}: alles zu, aber die Maus ist nicht wieder eingefangen");
        }

        // ---------------- jedes für sich und beide, in den Bildgrößen ----------------
        foreach (var size in (Vector2I[])[usual, .. RuleScreens])
        {
            window.Size = size;
            await Seconds(0.7);
            await Press(Key.E, true, false, "E");
            if (ui.Figure is not null || ui.CharacterRectForProbe.Size != Vector2.Zero) Fail("Im Inventar stehen noch Figur und Ausrüstung");
            await Seconds(0.3);
            CheckWindow($"E {size.X}", ui);
            Apart($"E {size.X}");
            Shot($"charakter_e_{size.X}{lang}");
            await Press(Key.C, true, true, "E, dann C");
            await Seconds(0.5);
            if (ui.Figure is null) Fail("Charakterfenster ohne Figur");
            CheckWindow($"beide {size.X}", ui);
            Apart($"beide {size.X}");
            Shot($"charakter_beide_{size.X}{lang}");
            await Press(Key.E, false, true, "E schließt nur das Inventar");
            await Seconds(0.3);
            CheckWindow($"C {size.X}", ui);
            Apart($"C {size.X}");
            Shot($"charakter_c_{size.X}{lang}");
            await Press(Key.C, false, false, "C schließt");
        }
        window.Size = usual;
        await Seconds(0.6);

        await Press(Key.C, false, true, "C aus der Welt");
        await Press(Key.Escape, false, false, "Esc schließt das Charakterfenster");
        await Press(Key.C, false, true, "C");
        await Press(Key.E, true, true, "C, dann E");
        await Press(Key.Escape, false, false, "Esc schließt beide");

        // ---------------- anziehen: ziehen und Umschalt-Klick ----------------
        await Press(Key.E, true, false, "E");
        await Press(Key.C, true, true, "C");
        await Seconds(0.4);
        async Task ShiftClick(Vector2 at)
        {
            Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at });
            await Seconds(0.15);
            foreach (bool down in (bool[])[true, false])
            {
                Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down, ShiftPressed = true });
                await Seconds(0.08);
            }
            await Seconds(0.25);
        }
        await MouseAt(ui.InventorySlotCenterForProbe(0), MouseButton.Left);
        await Until(() => client.Cursor.Id == helmet, 2, "Helm am Mauszeiger");
        await MouseAt(ui.ArmorSlotForProbe((int)ArmorPiece.Helmet), MouseButton.Left);
        await Until(() => client.Armor[(int)ArmorPiece.Helmet].Id == helmet && client.Cursor.IsEmpty, 3, "Helm ins Charakterfenster gezogen");
        await ShiftClick(ui.InventorySlotCenterForProbe(1));
        await Until(() => client.Armor[(int)ArmorPiece.Chest].Id == chest, 3, "Umschalt-Klick zieht den Harnisch an");
        await ShiftClick(ui.ArmorSlotForProbe((int)ArmorPiece.Chest));
        await Until(() => client.Armor[(int)ArmorPiece.Chest].IsEmpty && client.Inventory.CountOf(chest) == 1, 3, "und wieder aus");
        int back = Enumerable.Range(0, client.Inventory.Size).First(i => client.Inventory[i].Id == chest);
        await ShiftClick(ui.InventorySlotCenterForProbe(back));
        await Until(() => client.Armor[(int)ArmorPiece.Chest].Id == chest, 3, "und wieder an");

        // ---------------- die Werte ----------------
        var burden = ArmorRules.BurdenOf(client.Armor, client.Builds);
        double hunger = client.Stats!.HungerRate;
        await Until(() => System.Math.Abs(client.Stats!.HungerRate - (1 + burden.Hunger)) < 0.01, 3, "Hungerrate mit voller Rüstung vom Server");
        await Seconds(0.4);
        string sheet = ui.SheetTextForProbe;
        Note($"Werte: {sheet}");
        if (burden.Walk <= 0 || burden.Aim <= 0) Fail("Die Rüstung bremst und stört nicht");
        foreach (var want in new[]
                 {
                     $"Lauftempo {CharacterSheet.Percent(CharacterSheet.WalkFactor(burden))}", $"Hungerrate {CharacterSheet.Percent(1 + burden.Hunger)}",
                     $"Treffsicherheit {CharacterSheet.Percent(CharacterSheet.AimFactor(burden))}", $"Zieltempo {CharacterSheet.Percent(CharacterSheet.AimSpeedFactor(burden))}",
                     "Wundheilung 100 %", $"Verbandsdauer {CharacterSheet.Percent(CharacterSheet.BandageFactor(burden))}", "Außen ", "Regen: ",
                 })
            if (!sheet.Contains(want)) Fail($"Körperwerte ohne „{want}“ (vorher {hunger}): {sheet}");
        if (!ui.ArmorTextForProbe.Contains("Wucht")) Fail($"Schutzwerte fehlen: {ui.ArmorTextForProbe}");
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await Seconds(0.7);
            CheckWindow($"angezogen {size.X}", ui);
            Apart($"angezogen {size.X}");
            Shot($"charakter_angezogen_{size.X}{lang}");
        }
        // mit aufgeschlagenem Rezept wird das große Fenster breiter
        ui.ShowRecipeOf(ItemIds.FlintAxe);
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await Seconds(0.7);
            CheckWindow($"Rezept und Charakter {size.X}", ui);
            Apart($"Rezept und Charakter {size.X}");
            Shot($"charakter_rezept_{size.X}{lang}");
        }
        window.Size = new Vector2I(1024, 600);
        await Seconds(0.7);
        CheckWindow("klein", ui);
        Apart("klein");
        Shot($"charakter_1024{lang}");
        window.Size = usual;
        await Seconds(0.6);
        ui.ShowRecipeOf(0);
        await Press(Key.Escape, false, false, "Esc");

        // ---------------- Truhen: ohne Ausrüstung, mit und ohne Charakterfenster ----------------
        BlockPos[] boxes = [feet.Offset(-1, 0, -3), feet.Offset(1, 0, -3)];
        server.SetBlocks([.. boxes.Select(p => (p, BlockIds.Chest))]);
        await Until(() => client.World.GetBlock(boxes[1]) == BlockIds.Chest, 5, "Truhen stehen");
        server.PutInContainerForTest(boxes[0], 0, I(ItemIds.Berries, 7));
        client.UseBlock(boxes[0]);
        await Until(() => ui.MainOpen && client.Container is not null, 3, "Truhe offen");
        await Seconds(0.5);
        if (ui.Figure is not null || ui.CharacterOpen) Fail("Das Truhenfenster zeigt Ausrüstung");
        Shot($"charakter_truhe{lang}");
        await Press(Key.C, true, true, "C an der Truhe");
        client.OpenBeside(boxes[1]);
        await Until(() => ui.SidesForProbe.Count == 1, 3, "zweite Truhe daneben");
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await Seconds(0.8);
            CheckWindow($"Truhen und Charakter {size.X}", ui);
            Apart($"Truhen und Charakter {size.X}");
            var own = ui.CharacterRectForProbe;
            foreach (var side in ui.SidesForProbe)
                if (side.Rect.Grow(-1).Intersects(own) || side.Rect.Grow(-1).Intersects(ui.FrameForProbe.Rect)) Fail($"{size.X}: die Truhe daneben überlappt ({side.Rect})");
            Shot($"charakter_truhen_{size.X}{lang}");
        }
        window.Size = usual;
        await Seconds(0.6);
        await Press(Key.E, false, true, "E schließt die Truhen, das Charakterfenster bleibt");
        if (client.Container is not null || client.Sides.Any(c => c is not null)) Fail("Die Truhen sind noch offen");

        // ---------------- verschieben: es bleibt, wo man es hinschiebt ----------------
        var before = ui.CharacterRectForProbe;
        var grip = before.Position + new Vector2(70, 28);
        await Drag(grip, grip + new Vector2(-180, 60));
        await Seconds(0.3);
        var moved = ui.CharacterRectForProbe;
        if ((moved.Position - before.Position).Length() < 30) Fail($"Charakterfenster nicht verschoben: {before.Position} → {moved.Position}");
        await Press(Key.C, false, false, "C");
        await Press(Key.C, false, true, "C");
        await Seconds(0.3);
        if ((ui.CharacterRectForProbe.Position - moved.Position).Length() > 2) Fail($"Platz vergessen: {moved.Position} → {ui.CharacterRectForProbe.Position}");
        await Press(Key.E, true, true, "E");
        await Seconds(0.4);
        Apart("verschoben");
        Shot($"charakter_verschoben{lang}");

        // ---------------- das „?“ führt ins Lexikon ----------------
        await MouseAt(ui.CharacterHelpForProbe, MouseButton.Left);
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:charakter", 3, "Lexikonseite Charakter");
        await Seconds(0.6);
        if (s.LexiconScreen.Overflow() is { } overflow) Fail($"Lexikon Charakter: {overflow}");
        Shot($"charakter_lexikon{lang}");
        s.CloseLexicon();
        await Seconds(0.3);

        s.SetInventoryOpen(false);
        server.SetBlocks([.. boxes.Select(p => (p, BlockIds.Air))]);
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        server.SetHeadlampForTest("Probe", ItemStack.Empty);
        server.ClearInventoryForTest("Probe");
        for (int slot = 0; slot < ArmorRules.Slots; slot++) server.SetArmorForTest("Probe", slot, 0);
        WearPacks(s);
    }
}
