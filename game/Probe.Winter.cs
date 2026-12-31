using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// <c>WinterLook</c>: das Zaumzeug mit Kandare am Tier, im Gepäck und beim Reiten, magerndes Vieh beim Anschauen, der Bienenschwarm hinter dem Dieb,
/// Schlachten mit dem Hackmesser, und die Lexikonseiten dazu, auch in 1280 × 720 und mit großer Oberfläche.
/// </summary>
public partial class Probe
{
    private async Task WinterLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 11, 26, 12);
        Vec3d Spot(double side, double ahead, double up = 0) => new(feet.X + 0.5 + side, feet.Y + up, feet.Z + 0.5 + ahead);
        Vec3d Beast(int id) => server.AnimalPositionForTest(id) ?? throw new Exception("das Tier ist weg");
        async Task Look(int id, double side, double ahead, string shot, double up = 1.2, double atAhead = 0)
        {
            double yaw = s.Client.Entities[id].Yaw;
            Vec3d front = new(-Math.Sin(yaw), 0, -Math.Cos(yaw)), right = new(Math.Cos(yaw), 0, -Math.Sin(yaw));
            s.Player.Body.Position = Beast(id) + right * side + front * ahead;
            await Seconds(0.5);
            LookAt(s, Beast(id) + front * atAhead + new Vec3d(0, up, 0));
            await Seconds(0.6);
            Shot(shot);
        }

        // ---------------- Kandare ----------------
        int plain = server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Female, Spot(-3, -4));
        int curb = server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Female, Spot(3, -4));
        server.MakeMountForTest(plain, Tack.Saddle | Tack.Bridle | Tack.Tamed);
        server.MakeMountForTest(curb, Tack.Saddle | Tack.Tamed);
        server.SetSlotForTest("Probe", 0, new ItemStack(Curbs.Bridle, 1));
        await Until(() => s.Client.Inventory[0].Id == Curbs.Bridle && s.Client.Entities.ContainsKey(curb), 5, "Kandare im Gepäck");
        s.Client.SelectSlot(0);
        await Seconds(0.8);
        Shot("winter_01_in_der_hand");
        s.Client.UseMount(curb, false);
        await Until(() => server.MountForTest(curb)?.Tack == (Tack.Saddle | Tack.Bridle | Tack.Curb | Tack.Tamed), 5, "Kandare angelegt");
        s.Client.SelectSlot(8);
        s.Hud.Visible = false;
        await Look(plain, 1.7, 1.6, "winter_02_einfach", 1.6, 0.9);
        await Look(curb, 1.7, 1.6, "winter_03_kandare", 1.6, 0.9);
        await Look(curb, 0.7, 2.6, "winter_04_kandare_vorn", 1.6, 0.9);
        await Look(curb, 3.4, 0.2, "winter_05_kandare_seite");
        s.Hud.Visible = true;

        // Einmal vorwärts, loslassen: Es läuft weiter; rückwärts bremst
        s.Player.Body.Position = Beast(curb) + new Vec3d(1.5, 0, 0);
        await Seconds(0.4);
        s.Client.UseMount(curb, false);
        await Until(() => s.Client.MountId == curb, 5, "aufgesessen");
        s.Client.MountBody.Yaw = Math.PI; // nach Süden, dort ist die Koppel kürzer: erst wenden
        s.Client.MountBody.Yaw = 0;
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.35;
        var none = default(MoveInput);
        s.Player.ProbeInput = none;
        await Seconds(0.5); // die Tasten zählen erst nach dem Loslassen
        s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
        await Seconds(0.3);
        s.Player.ProbeInput = none;
        await Seconds(0.7);
        double from = s.Client.MountBody.Position.Z;
        await Seconds(1);
        double went = from - s.Client.MountBody.Position.Z;
        Shot("winter_06_laeuft_von_selbst");
        s.Player.ProbeInput = new MoveInput(-1, 0, false, false, false);
        await Seconds(1.2);
        double stood = s.Client.MountBody.Position.Z;
        await Seconds(0.6);
        double drift = Math.Abs(s.Client.MountBody.Position.Z - stood);
        s.Player.ProbeInput = none;
        await Seconds(0.2);
        Note($"Kandare: läuft losgelassen {went:0.0} Blöcke in einer Sekunde, nach dem Bremsen {drift:0.00}");
        if (went < 1.5) Fail("Mit Kandare läuft das Tier nicht weiter");
        if (drift > 0.1) Fail("Gebremst steht das Tier nicht");
        s.Client.LeaveMount();
        await Until(() => s.Client.MountId == 0, 5, "abgestiegen");
        s.Player.ProbeInput = null;
        server.RemoveCreaturesNearForTest(feet.Center, 60);

        // ---------------- Vieh im Frost ----------------
        s.Player.Body.Position = Spot(0, 0);
        server.AirTemperatureForTest = -10;
        int fed = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, Spot(-2.5, -3), 3), lean = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, Spot(2.5, -3), 3);
        server.SetFodderForTest(fed, 0.9, ateHoursAgo: 0, tame: true);
        server.SetFodderForTest(lean, 0.4, ateHoursAgo: 2000, tame: true);
        await Until(() => s.Client.Entities.ContainsKey(lean), 5, "Schafe");
        s.Client.SelectSlot(8);
        foreach (var (id, name) in new[] { (fed, "winter_07_gefuettert"), (lean, "winter_08_magert_ab") })
        {
            s.Player.Body.Position = Beast(id) + new Vec3d(0, 0, 2.2);
            await Seconds(0.4);
            LookAt(s, Beast(id) + new Vec3d(0, 0.6, 0));
            await Seconds(0.2);
            await Click();
            await Seconds(0.6);
            Shot(name);
        }
        server.RemoveCreaturesNearForTest(feet.Center, 60);
        server.AirTemperatureForTest = null;

        // ---------------- Hackmesser ----------------
        s.Player.Body.Position = Spot(0, 0);
        int cow = server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, Spot(0, -2.4), 3, herd: 7);
        for (int i = 0; i < 3; i++) server.SetFodderForTest(server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, Spot(-5 + 5 * i, -7), 3, herd: 7), tame: true);
        server.SetFodderForTest(cow, tame: true);
        server.SetSlotForTest("Probe", 0, new ItemStack(ToolForms.Of(Metal.Iron, ToolForm.Cleaver), 1));
        s.Client.SelectSlot(0);
        await Until(() => s.Client.Entities.ContainsKey(cow) && !s.Client.Inventory[0].IsEmpty, 5, "Rinder");
        await Seconds(1);
        s.Player.Body.Position = Beast(cow) + new Vec3d(0, 0, 1.7); // sie läuft in der Zeit umher, und die Klinge reicht nicht weit
        await Seconds(0.4);
        LookAt(s, Beast(cow) + new Vec3d(0, 0.9, 0));
        Shot("winter_09_vor_dem_hieb");
        s.Client.Attack(cow);
        var where = Beast(cow);
        await Until(() => server.AnimalForTest(cow) is null, 5, "mit einem Hieb");
        await Seconds(1);
        LookAt(s, where + new Vec3d(0, 0.4, -1));
        await Seconds(0.5);
        Shot("winter_09_geschlachtet");
        server.RemoveCreaturesNearForTest(feet.Center, 60);

        // ---------------- Bienen ----------------
        server.ClearInventoryForTest("Probe");
        var skep = feet.Offset(0, 0, -4);
        server.SetBlocks((skep, BlockIds.SkepFull));
        await Until(() => s.Client.World.GetBlock(skep) == BlockIds.SkepFull, 5, "voller Korb");
        s.Player.Body.Position = Spot(0, 0);
        LookAt(s, skep.Center);
        server.RunCommand("/modus ueberleben Probe");
        await Seconds(0.5);
        s.Client.RequestBreak(skep);
        await Until(() => s.Client.Entities.Values.Any(e => e.Kind == ThrownKinds.BeeMob), 5, "der Schwarm jagt los");
        await Seconds(0.6);
        if (s.Client.Entities.Values.FirstOrDefault(e => e.Kind == ThrownKinds.BeeMob) is { } bees) LookAt(s, bees.Position);
        await Seconds(0.15);
        Shot("winter_10_schwarm");
        server.RemoveCreaturesNearForTest(feet.Center, 60);
        await Until(() =>
        {
            if (server.BeeMobsForTest() is not [var one, ..]) return true;
            s.Client.Attack(one.Id);
            return false;
        }, 20, "vertrieben");
        server.SetHealthForTest("Probe", 100);

        // ---------------- Sinnbilder und Lexikon ----------------
        server.SetSlotForTest("Probe", 0, new ItemStack(Tacks.Bridle, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(Curbs.Bridle, 1));
        await Until(() => s.Client.Inventory[1].Id == Curbs.Bridle, 5, "beide Zaumzeuge");
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot("winter_11_sinnbilder");
        s.SetInventoryOpen(false);
        var window = GetWindow();
        var whole = window.Size;
        foreach (var (size, ui) in new (Vector2I, double)[] { (whole, 1), (new(1280, 720), 1), (new(1920, 1080), 1.5) })
        {
            window.Size = size;
            GameSettings.Set(GameOptions.UiScale, ui);
            await Seconds(0.8);
            foreach (string page in new[] { "guide:reiten", "guide:herden", "guide:kadaver", "guide:jagd", "guide:baeren", "guide:waschbaeren", "guide:imkern", "guide:bienen", $"item:{Curbs.Bridle}" })
            {
                s.LexiconScreen.Open(page);
                await Seconds(0.6);
                string name = $"winter_lex_{page.Split(':')[^1]}_{size.X}_{ui * 100:0}";
                Shot(name);
                if (page is "guide:reiten" or "guide:herden" or "guide:imkern" && s.LexiconScreen.ScrollForProbe(700))
                {
                    await Seconds(0.3);
                    Shot(name + "_unten");
                }
                if (s.LexiconScreen.Overflow() is { } problem) Fail($"Lexikon {page} bei {size.X}: {problem}");
                s.LexiconScreen.Close();
                await Seconds(0.2);
            }
        }
        window.Size = whole;
        GameSettings.Set(GameOptions.UiScale, 1);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);
    }
}
