using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content.Classes;
using Selfcraft.Core.Items;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>Probelauf zur Klassenwahl: Fenster, Klicks, Esc und /klasse, die Werte, die Wächterwaffen, das Lexikon und die abgestellte Regel.</summary>
public partial class Probe
{
    /// <summary>Das Wahlfenster soll im Probelauf aufgehen (sonst nie: es hielte jeden anderen Schritt auf).</summary>
    internal static bool ClassWindowWanted;

    partial void ClassesSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Klassen", ClassLook));

    private async Task ClassLook(GameSession s)
    {
        var client = s.Client;
        var server = s.Server!;
        async Task Click(Vector2 at)
        {
            Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at });
            await Seconds(0.15);
            foreach (bool down in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down });
                await Seconds(0.05);
            }
            await Seconds(0.2);
        }
        async Task Tap(Key key)
        {
            foreach (bool down in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down });
                await Frame();
            }
            await Seconds(0.2);
        }
        bool Open() => s.ClassWindow?.IsOpen == true;

        client.SendChat("/wetter klar");
        client.SendChat("/zeit 11");
        server.ClearInventoryForTest("Probe");
        await Until(() => client.Stats is not null, 4, "Werte da");
        float health = client.Stats!.MaxHealth;
        if (client.ChosenClass != ClassId.Commoner || !client.MayChooseClass) Fail("Wer neu ist, ist Bürger und darf wählen");
        if (Open()) Fail("Im Probelauf geht das Fenster nicht von selbst auf");

        ClassWindowWanted = true;
        client.SendChat("/klasse");
        await Until(Open, 4, "Wahlfenster offen");
        var window = s.ClassWindow!;
        await Seconds(0.8);
        Shot("2520_klassenwahl_buerger");
        await Click(window.PickButton(ClassId.Hunter).GetGlobalRect().GetCenter());
        await Until(() => window.Picked == ClassId.Hunter, 3, "Klick auf Jäger");
        await Seconds(0.3);
        Shot("2520_klassenwahl_jaeger");
        await Tap(Key.Escape);
        if (Open()) Fail("Esc schließt das Wahlfenster nicht");
        if (!client.MayChooseClass || client.ChosenClass != ClassId.Commoner) Fail("Esc wählt nichts");
        if (!MouseCapture.Captured) Fail("Nach Esc ist die Maus nicht wieder gefangen");

        client.SendChat("/klasse");
        await Until(Open, 4, "mit /klasse wieder offen");
        await Seconds(0.3);
        await Click(window.PickButton(ClassId.Blackguard).GetGlobalRect().GetCenter());
        await Seconds(0.3);
        Shot("2520_klassenwahl_waechter");
        await Click(window.ConfirmButton.GetGlobalRect().GetCenter());
        await Until(() => client.ChosenClass == ClassId.Blackguard && !client.MayChooseClass && !Open(), 4, "Wächter gewählt, Fenster zu");
        await Until(() => Math.Abs(client.Stats!.MaxHealth - (health + 5)) < 0.01f, 4, "fünf Lebenspunkte mehr");
        Note($"Lebenspunkte {health} → {client.Stats!.MaxHealth}, Lauftempo × {client.ClassStats.Factor(ClassStat.Walk)}");

        client.SendChat($"/gib {ItemRegistry.Get(ItemIds.GuardBlade).Key}");
        await Until(() => client.Inventory.CountOf(ItemIds.GuardBlade) == 1, 4, "Wächterklinge");
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.GuardShield, 1));
        await Until(() => client.OffHand.Id == ItemIds.GuardShield, 4, "Wächterschild in der Zweithand");
        client.SelectSlot(0);
        s.Player.Body.Pitch = -0.15;
        await Seconds(1);
        Shot("2521_klinge_und_schild");
        await Tap(Key.F5);
        await Seconds(1);
        Shot("2521_waechter_von_aussen");
        await Tap(Key.F5);
        await Tap(Key.F5);
        if (s.Player.View != CameraView.First) Fail("zurück in die Ich-Ansicht");

        s.SetInventoryOpen(true);
        await Seconds(0.4);
        s.InventoryScreen.OpenCharacter();
        await Seconds(1);
        Shot("2522_figur_mit_klasse");
        s.SetInventoryOpen(false);
        await Seconds(0.4);

        s.OpenLexicon("guide:klassen");
        await Seconds(1.2);
        Shot("2523_lexikon_klassen");
        s.CloseLexicon();
        await Seconds(0.4);

        client.SendChat("/regel klassen aus");
        await Until(() => !client.Rules.CharacterClasses && Math.Abs(client.Stats!.MaxHealth - health) < 0.01f, 4, "ohne Klassen sind alle Bürger");
        if (client.ClassStats.Id != ClassId.Commoner) Fail("Werte gelten trotz abgestellter Klassen");
        client.SendChat("/regel klassen an");
        await Until(() => client.Rules.CharacterClasses && Math.Abs(client.Stats!.MaxHealth - (health + 5)) < 0.01f, 4, "Klassen wieder an");

        client.SendChat("/klasse neu");
        await Until(() => client.MayChooseClass && Open(), 4, "Admin erlaubt eine neue Wahl");
        // stirbt man beim Wählen, macht das Fenster dem Todesbildschirm Platz und kommt danach wieder
        server.HurtPlayerForTest("Probe", 500);
        await Until(() => s.Hud.DeathVisible && !Open(), 5, "Todesbildschirm statt Wahlfenster");
        client.Respawn();
        await Until(() => !s.Hud.DeathVisible && Open(), 5, "Wahlfenster nach dem Aufstehen wieder da");
        await Tap(Key.Escape);
        if (Open()) Fail("Esc schließt das Wahlfenster nicht");
        ClassWindowWanted = false;
    }
}
